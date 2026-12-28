import com.google.gson.*;
import dev.kosmx.playerAnim.api.TransformType;
import dev.kosmx.playerAnim.api.layered.KeyframeAnimationPlayer;
import dev.kosmx.playerAnim.core.data.KeyframeAnimation;
import dev.kosmx.playerAnim.core.data.gson.GeckoLibSerializer;
import dev.kosmx.playerAnim.core.util.Vec3f;

import javax.imageio.ImageIO;
import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import java.nio.file.*;
import java.util.*;
import java.util.List;

/**
 * Contact sheets of the generated animations, sampled through the real PlayerAnimator classes.
 *   java -cp player-animation-lib.jar;gson.jar scripts/Preview.java <project dir> <out dir> [sheet=name,name,...]...
 * Third person rows: 3/4 view and side view. "_fp" rows: the eye view, with the First-Person Model body offset.
 */
public class Preview {
    static final int W = 150, H = 190;
    static Path root;
    static JsonObject manifest;

    record Box(float[] o, float[] s, Color c) {}

    static final Map<String, Object[]> PARTS = new LinkedHashMap<>();
    static {
        PARTS.put("torso", new Object[]{new float[]{0, 0, 0}, new Box(new float[]{-4, 0, -2}, new float[]{8, 12, 4}, new Color(86, 96, 74))});
        PARTS.put("head", new Object[]{new float[]{0, 0, 0}, new Box(new float[]{-4, -8, -4}, new float[]{8, 8, 8}, new Color(196, 152, 120))});
        PARTS.put("rightLeg", new Object[]{new float[]{-1.9f, 12, 0.1f}, new Box(new float[]{-2, 0, -2}, new float[]{4, 12, 4}, new Color(66, 70, 86))});
        PARTS.put("leftLeg", new Object[]{new float[]{1.9f, 12, 0.1f}, new Box(new float[]{-2, 0, -2}, new float[]{4, 12, 4}, new Color(84, 90, 112))});
        PARTS.put("rightArm", new Object[]{new float[]{-5, 2, 0}, new Box(new float[]{-3, -2, -2}, new float[]{4, 12, 4}, new Color(170, 92, 70))});
        PARTS.put("leftArm", new Object[]{new float[]{5, 2, 0}, new Box(new float[]{-1, -2, -2}, new float[]{4, 12, 4}, new Color(84, 138, 150))});
    }

    static double[][] rot(double x, double y, double z) {
        double cp = Math.cos(x), sp = Math.sin(x), cy = Math.cos(y), sy = Math.sin(y), cr = Math.cos(z), sr = Math.sin(z);
        return new double[][]{{cr * cy, cr * sy * sp - sr * cp, cr * sy * cp + sr * sp}, {sr * cy, sr * sy * sp + cr * cp, sr * sy * cp - cr * sp}, {-sy, cy * sp, cy * cp}};
    }

    static double[] ap(double[][] m, double[] v) {
        return new double[]{m[0][0] * v[0] + m[0][1] * v[1] + m[0][2] * v[2], m[1][0] * v[0] + m[1][1] * v[1] + m[1][2] * v[2], m[2][0] * v[0] + m[2][1] * v[1] + m[2][2] * v[2]};
    }

    static double[] plus(double[] a, double[] b) { return new double[]{a[0] + b[0], a[1] + b[1], a[2] + b[2]}; }

    interface Xf { double[] go(double[] p); }

    static class Canvas {
        final BufferedImage img;
        final int ox, oy;
        final double[] z = new double[W * H];
        Canvas(BufferedImage i, int x, int y) { img = i; ox = x; oy = y; Arrays.fill(z, 1e9); }

        void tri(double[] a, double[] b, double[] c, int rgb) {
            int x0 = (int) Math.max(0, Math.floor(Math.min(a[0], Math.min(b[0], c[0])))), x1 = (int) Math.min(W - 1, Math.ceil(Math.max(a[0], Math.max(b[0], c[0]))));
            int y0 = (int) Math.max(0, Math.floor(Math.min(a[1], Math.min(b[1], c[1])))), y1 = (int) Math.min(H - 1, Math.ceil(Math.max(a[1], Math.max(b[1], c[1]))));
            double d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1]);
            if (Math.abs(d) < 1e-9) return;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) {
                double u = ((b[1] - c[1]) * (x - c[0]) + (c[0] - b[0]) * (y - c[1])) / d, v = ((c[1] - a[1]) * (x - c[0]) + (a[0] - c[0]) * (y - c[1])) / d, w = 1 - u - v;
                if (u < -1e-6 || v < -1e-6 || w < -1e-6) continue;
                double depth = u * a[2] + v * b[2] + w * c[2];
                if (depth < z[y * W + x]) { z[y * W + x] = depth; img.setRGB(ox + x, oy + y, rgb); }
            }
        }

        /** Quad in view space with near clipping when perspective is on. */
        void quad(double[][] p, Color c, boolean persp) {
            double[] e1 = {p[1][0] - p[0][0], p[1][1] - p[0][1], p[1][2] - p[0][2]}, e2 = {p[3][0] - p[0][0], p[3][1] - p[0][1], p[3][2] - p[0][2]};
            double[] n = {e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]};
            double l = Math.sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]) + 1e-9;
            double sh = 0.55 + 0.45 * Math.abs(n[0] * 0.3 + n[1] * -0.75 + n[2] * 0.55) / l;
            int rgb = new Color((int) (c.getRed() * sh), (int) (c.getGreen() * sh), (int) (c.getBlue() * sh)).getRGB();
            List<double[]> poly = new ArrayList<>(List.of(p));
            if (persp) {
                double near = 0.8;
                List<double[]> out = new ArrayList<>();
                for (int i = 0; i < poly.size(); i++) {
                    double[] a = poly.get(i), b = poly.get((i + 1) % poly.size());
                    if (a[2] >= near) out.add(a);
                    if ((a[2] >= near) != (b[2] >= near)) {
                        double k = (near - a[2]) / (b[2] - a[2]);
                        out.add(new double[]{a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k, near});
                    }
                }
                poly = new ArrayList<>();
                double f = W * 9 / 32.0 / Math.tan(Math.toRadians(35));      // the 16:9 frame is the band between the grey lines
                for (double[] v : out) poly.add(new double[]{W / 2.0 + v[0] / v[2] * f, H / 2.0 + v[1] / v[2] * f, v[2]});
            }
            for (int i = 1; i + 1 < poly.size(); i++) tri(poly.get(0), poly.get(i), poly.get(i + 1), rgb);
        }

        void box(double[] o, double[] s, Color c, Xf xf, boolean persp) {
            double[][] v = new double[8][];
            for (int i = 0; i < 8; i++) v[i] = xf.go(new double[]{o[0] + ((i & 1) != 0 ? s[0] : 0), o[1] + ((i & 2) != 0 ? s[1] : 0), o[2] + ((i & 4) != 0 ? s[2] : 0)});
            int[][] f = {{0, 1, 3, 2}, {4, 5, 7, 6}, {0, 1, 5, 4}, {2, 3, 7, 6}, {0, 2, 6, 4}, {1, 3, 7, 5}};
            for (int[] q : f) quad(new double[][]{v[q[0]], v[q[1]], v[q[2]], v[q[3]]}, c, persp);
        }
    }

    static final Map<String, JsonObject> MODELS = new HashMap<>();
    static final Map<String, BufferedImage> TEX = new HashMap<>();

    static void prop(Canvas cv, String name, boolean right, Xf arm, double[] itemRot, Xf view, boolean persp) throws Exception {
        JsonObject m = MODELS.computeIfAbsent(name, k -> {
            try { return JsonParser.parseString(Files.readString(root.resolve("src/main/resources/assets/tls_body_animations/models/item/" + k + ".json"))).getAsJsonObject(); }
            catch (Exception e) { return new JsonObject(); }
        });
        // ItemInHandLayer: XP(-90) * YP(180), then translate(+-1/16, 2/16, -10/16), then PlayerAnimator's item rotation
        double[][] base = {{-1, 0, 0}, {0, 0, -1}, {0, -1, 0}}, ir = rot(itemRot[0], itemRot[1], itemRot[2]);
        double sx = right ? 1 : -1;
        if (!m.has("elements")) {
            cv.box(new double[]{-1, -1, -2}, new double[]{2, 2, 4}, new Color(230, 210, 90), p -> view.go(arm.go(ap(base, plus(ap(ir, p), new double[]{sx, 2, -10})))), persp);
            return;
        }
        double[] tr = {0, 0, 0}, ro = {0, 0, 0}, sc = {1, 1, 1};
        JsonObject disp = m.getAsJsonObject("display");
        if (disp != null && disp.has("thirdperson_righthand")) {
            JsonObject d = disp.getAsJsonObject("thirdperson_righthand");
            for (int i = 0; i < 3; i++) {
                if (d.has("translation")) tr[i] = d.getAsJsonArray("translation").get(i).getAsDouble();
                if (d.has("rotation")) ro[i] = Math.toRadians(d.getAsJsonArray("rotation").get(i).getAsDouble());
                if (d.has("scale")) sc[i] = d.getAsJsonArray("scale").get(i).getAsDouble();
            }
        }
        if (!right) { tr[0] = -tr[0]; ro[1] = -ro[1]; ro[2] = -ro[2]; }
        // ItemTransform uses rotationXYZ: Rx * Ry * Rz
        double[][] rx = rot(ro[0], 0, 0), ry = rot(0, ro[1], 0), rz = rot(0, 0, ro[2]);
        BufferedImage tex = TEX.computeIfAbsent(name, k -> {
            try { return ImageIO.read(root.resolve("src/main/resources/assets/tls_body_animations/textures/item/" + k + ".png").toFile()); } catch (Exception e) { return null; }
        });
        for (JsonElement el : m.getAsJsonArray("elements")) {
            JsonObject e = el.getAsJsonObject();
            double[] f = new double[3], t = new double[3];
            for (int i = 0; i < 3; i++) { f[i] = e.getAsJsonArray("from").get(i).getAsDouble(); t[i] = e.getAsJsonArray("to").get(i).getAsDouble() - f[i]; }
            double[][] er = rot(0, 0, 0);
            double[] eo = {8, 8, 8};
            if (e.has("rotation")) {
                JsonObject r = e.getAsJsonObject("rotation");
                double a = Math.toRadians(r.get("angle").getAsDouble());
                String ax = r.get("axis").getAsString();
                er = rot(ax.equals("x") ? a : 0, ax.equals("y") ? a : 0, ax.equals("z") ? a : 0);
                for (int i = 0; i < 3; i++) eo[i] = r.getAsJsonArray("origin").get(i).getAsDouble();
            }
            Color c = new Color(200, 200, 90);
            if (tex != null) {
                JsonArray uv = e.getAsJsonObject("faces").entrySet().iterator().next().getValue().getAsJsonObject().getAsJsonArray("uv");
                long R = 0, G = 0, B = 0, n = 0;
                double k = tex.getWidth() / 16.0;
                int ux0 = (int) (Math.min(uv.get(0).getAsDouble(), uv.get(2).getAsDouble()) * k), ux1 = (int) Math.ceil(Math.max(uv.get(0).getAsDouble(), uv.get(2).getAsDouble()) * k);
                int uy0 = (int) (Math.min(uv.get(1).getAsDouble(), uv.get(3).getAsDouble()) * k), uy1 = (int) Math.ceil(Math.max(uv.get(1).getAsDouble(), uv.get(3).getAsDouble()) * k);
                for (int y = uy0; y < Math.max(uy1, uy0 + 1) && y < tex.getHeight(); y++) for (int x = ux0; x < Math.max(ux1, ux0 + 1) && x < tex.getWidth(); x++) {
                    int q = tex.getRGB(x, y); if ((q >>> 24) == 0) continue; R += q >> 16 & 255; G += q >> 8 & 255; B += q & 255; n++;
                }
                if (n > 0) c = new Color((int) (R / n), (int) (G / n), (int) (B / n));
            }
            final double[][] fr = er;
            cv.box(f, t, c, p -> {
                double[] q = ap(fr, new double[]{p[0] - eo[0], p[1] - eo[1], p[2] - eo[2]});
                q = new double[]{(q[0] + eo[0] - 8) * sc[0], (q[1] + eo[1] - 8) * sc[1], (q[2] + eo[2] - 8) * sc[2]};
                q = plus(ap(rx, ap(ry, ap(rz, q))), tr);
                return view.go(arm.go(ap(base, plus(ap(ir, q), new double[]{sx, 2, -10}))));
            }, persp);
        }
    }

    static void draw(BufferedImage img, int cx, int cy, KeyframeAnimation anim, String name, int tick, int mode) throws Exception {
        KeyframeAnimationPlayer pl = new KeyframeAnimationPlayer(anim, tick);
        pl.setupAnim(0f);
        String key = name.replace("_fp", "");
        JsonObject info = manifest.getAsJsonObject("animations").getAsJsonObject(key);
        Vec3f bp = pl.get3DTransform("body", TransformType.POSITION, 0f, Vec3f.ZERO), br = pl.get3DTransform("body", TransformType.ROTATION, 0f, Vec3f.ZERO);
        double[] shift = {-bp.getX() * 16, -bp.getY() * 16, bp.getZ() * 16};
        double[][] brm = rot(-br.getX(), -br.getY(), br.getZ());
        double drop = key.contains("crouch") ? 2.13 : 0;
        Xf body = p -> { double[] q = ap(brm, new double[]{p[0], p[1] - 12.8, p[2]}); return new double[]{q[0] + shift[0], q[1] + 12.8 + shift[1] + drop, q[2] + shift[2]}; };
        boolean persp = mode == 2;
        double pitch = Math.toRadians(info.get("cam_pitch").getAsDouble());
        double ya = Math.toRadians(mode == 0 ? -38 : 90), el = Math.toRadians(mode == 0 ? 14 : 4), sc = 4.6;
        Xf view = persp ? p -> {
            double x = p[0], y = p[1] + 3.63, z = p[2] + 4.27;
            return new double[]{x, y * Math.cos(pitch) + z * Math.sin(pitch), y * Math.sin(pitch) - z * Math.cos(pitch)};
        } : p -> {
            double x = p[0] * Math.cos(ya) - p[2] * Math.sin(ya), z = p[0] * Math.sin(ya) + p[2] * Math.cos(ya), y = p[1] - 9;
            return new double[]{W / 2.0 + x * sc, H / 2.0 + (y * Math.cos(el) - z * Math.sin(el)) * sc, z * Math.cos(el) + y * Math.sin(el) + 100};
        };
        Canvas cv = new Canvas(img, cx, cy);
        if (!persp) cv.quad(new double[][]{view.go(new double[]{-14, 24, -18}), view.go(new double[]{14, 24, -18}), view.go(new double[]{14, 24, 14}), view.go(new double[]{-14, 24, 14})}, new Color(52, 54, 50), false);
        for (var en : PARTS.entrySet()) {
            if (persp && en.getKey().equals("head")) continue;
            float[] d = (float[]) en.getValue()[0];
            Box b = (Box) en.getValue()[1];
            Vec3f pos = pl.get3DTransform(en.getKey(), TransformType.POSITION, 0f, new Vec3f(d[0], d[1], d[2]));
            Vec3f r = pl.get3DTransform(en.getKey(), TransformType.ROTATION, 0f, Vec3f.ZERO);
            double[][] m = rot(r.getX(), r.getY(), r.getZ());
            double[] o = {pos.getX(), pos.getY(), pos.getZ()};
            Xf part = p -> body.go(plus(ap(m, p), o));
            double[] bo = {b.o[0], b.o[1], b.o[2]}, bs = {b.s[0], b.s[1], b.s[2]};
            cv.box(bo, bs, b.c, p -> view.go(part.go(p)), persp);
            if (en.getKey().equals("head")) {
                cv.box(new double[]{-3, -5, -4.3}, new double[]{2, 1, .4}, Color.BLACK, p -> view.go(part.go(p)), persp);
                cv.box(new double[]{1, -5, -4.3}, new double[]{2, 1, .4}, Color.BLACK, p -> view.go(part.go(p)), persp);
                cv.box(new double[]{-4.2, -8.3, -4.2}, new double[]{8.4, 2.4, 8.4}, new Color(60, 56, 44), p -> view.go(part.go(p)), persp);
            }
            boolean right = en.getKey().equals("rightArm");
            String pk = right ? "prop_r" : "prop_l";
            if (en.getKey().endsWith("Arm")) {
                String pr = info.has(pk) ? info.get(pk).getAsString() : null;
                if (pr == null && right && (key.contains("drink") || key.contains("eat") || key.contains("radio"))) pr = "generic";
                if (pr == null && !right && key.contains("terminal")) pr = "generic";
                if (pr != null) {
                    Vec3f ir = pl.get3DTransform(right ? "rightItem" : "leftItem", TransformType.ROTATION, 0f, Vec3f.ZERO);
                    prop(cv, pr, right, part, new double[]{ir.getX(), ir.getY(), ir.getZ()}, view, persp);
                }
            }
        }
    }

    public static void main(String[] a) throws Exception {
        root = Path.of(a[0]);
        Path out = Path.of(a[1]);
        Files.createDirectories(out);
        manifest = JsonParser.parseString(Files.readString(root.resolve("src/main/resources/tls_body_animations/manifest.json"))).getAsJsonObject();
        Map<String, KeyframeAnimation> anims = new TreeMap<>();
        int checked = 0, bad = 0;
        try (var st = Files.list(root.resolve("src/main/resources/assets/tls_body_animations/player_animations"))) {
            for (Path p : (Iterable<Path>) st.sorted()::iterator) {
                JsonObject js = JsonParser.parseString(Files.readString(p)).getAsJsonObject();
                List<KeyframeAnimation> l = GeckoLibSerializer.deserialize(js);
                KeyframeAnimation k = l.get(0);
                String n = p.getFileName().toString().replace(".json", "");
                if (l.size() != 1 || !k.getName().equals(n)) { System.out.println("BAD NAME " + n); bad++; }
                anims.put(n, k);
                int ticks = manifest.getAsJsonObject("animations").getAsJsonObject(n.replace("_fp", "")).get("ticks").getAsInt();
                boolean loop = manifest.getAsJsonObject("animations").getAsJsonObject(n.replace("_fp", "")).get("loop").getAsBoolean();
                if (k.isInfinite() != loop || k.endTick != (loop ? ticks - 1 : ticks)) { System.out.println("BAD LENGTH " + n + " end=" + k.endTick + " want " + ticks); bad++; }
                for (var bone : js.getAsJsonObject("animations").getAsJsonObject(n).getAsJsonObject("bones").entrySet()) {      // keys land on the right ticks
                    JsonObject rj = bone.getValue().getAsJsonObject().getAsJsonObject("rotation");
                    for (var key : rj.entrySet()) {
                        int want = (int) Math.floor(Double.parseDouble(key.getKey()) * 20 + 1e-6);
                        KeyframeAnimationPlayer pl = new KeyframeAnimationPlayer(k, want);
                        pl.setupAnim(0f);
                        Vec3f v = pl.get3DTransform(bone.getKey(), TransformType.ROTATION, 0f, Vec3f.ZERO);
                        double[] got = {v.getX(), v.getY(), v.getZ()};
                        for (int i = 0; i < 3; i++) {
                            double exp = Math.toRadians(key.getValue().getAsJsonObject().getAsJsonArray("vector").get(i).getAsDouble()) * (bone.getKey().equals("body") && i < 2 ? -1 : 1);
                            double diff = Math.abs(Math.IEEEremainder(exp - got[i], Math.PI * 2));
                            checked++;
                            if (diff > 0.002) { bad++; if (bad < 20) System.out.printf("MISMATCH %s %s key %s axis %d: %.4f vs %.4f%n", n, bone.getKey(), key.getKey(), i, exp, got[i]); }
                        }
                    }
                }
            }
        }
        System.out.println(anims.size() + " animations parsed by PlayerAnimator, " + checked + " key values compared, " + bad + " mismatches");
        for (int s = 2; s < a.length; s++) {
            String[] kv = a[s].split("=");
            String[] names = kv[1].split(",");
            int cols = 9, rows = 0;
            for (String n : names) rows += n.endsWith("_fp") ? 1 : 2;
            BufferedImage img = new BufferedImage(cols * W, rows * H, BufferedImage.TYPE_INT_RGB);
            Graphics2D g = img.createGraphics();
            g.setColor(new Color(30, 32, 34)); g.fillRect(0, 0, img.getWidth(), img.getHeight());
            int row = 0;
            for (String n : names) {
                KeyframeAnimation k = anims.get(n);
                boolean fp = n.endsWith("_fp");
                for (int v = 0; v < (fp ? 1 : 2); v++, row++) for (int c = 0; c < cols; c++) {
                    int t = Math.round((k.endTick) * (c + (k.isInfinite() ? 0 : 0.5f)) / cols);
                    draw(img, c * W, row * H, k, n, t, fp ? 2 : v);
                    g.setColor(new Color(90, 94, 98)); g.drawRect(c * W, row * H, W, H);
                    if (fp) { g.drawLine(c * W, row * H + H / 2 - W * 9 / 32, c * W + W, row * H + H / 2 - W * 9 / 32); g.drawLine(c * W, row * H + H / 2 + W * 9 / 32, c * W + W, row * H + H / 2 + W * 9 / 32); }
                    g.setColor(Color.WHITE); g.drawString("t" + t, c * W + 4, row * H + 13);
                    if (c == 1) g.drawString(n, c * W + 34, row * H + 13);
                }
            }
            ImageIO.write(img, "png", new File(out.toFile(), kv[0] + ".png"));
        }
        System.exit(bad > 0 ? 1 : 0);
    }
}
