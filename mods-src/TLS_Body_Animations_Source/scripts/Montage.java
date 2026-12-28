import java.awt.*;
import java.awt.image.BufferedImage;
import java.io.File;
import java.util.Arrays;
import javax.imageio.ImageIO;

/** java Montage.java <dir with screenshots> <out.png>: third-person shots are cropped around the player. */
public class Montage {
    public static void main(String[] a) throws Exception {
        File[] f = new File(a[0]).listFiles((d, n) -> n.endsWith(".png"));
        Arrays.sort(f);
        int w = 320, h = 180, cols = 4;
        BufferedImage out = new BufferedImage(w * cols, (h + 14) * ((f.length + cols - 1) / cols), BufferedImage.TYPE_INT_RGB);
        Graphics2D g = out.createGraphics();
        g.setRenderingHint(RenderingHints.KEY_INTERPOLATION, RenderingHints.VALUE_INTERPOLATION_BILINEAR);
        for (int i = 0; i < f.length; i++) {
            BufferedImage s = ImageIO.read(f[i]);
            int x = i % cols * w, y = i / cols * (h + 14);
            if (f[i].getName().matches(".*_[3f]_t.*")) {
                int cw = s.getWidth() * 2 / 5, ch = s.getHeight() * 2 / 5, cx = (s.getWidth() - cw) / 2, cy = s.getHeight() * 43 / 100;
                g.drawImage(s, x, y + 14, x + w, y + 14 + h, cx, cy, cx + cw, cy + ch, null);
            } else {
                g.drawImage(s, x, y + 14, w, h, null);
            }
            g.setColor(Color.WHITE);
            g.drawString(f[i].getName().replace(".png", ""), x + 2, y + 11);
        }
        ImageIO.write(out, "png", new File(a[1]));
    }
}