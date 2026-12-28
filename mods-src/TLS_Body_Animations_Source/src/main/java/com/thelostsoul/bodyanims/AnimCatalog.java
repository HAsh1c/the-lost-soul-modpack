package com.thelostsoul.bodyanims;

import com.google.gson.JsonArray;
import com.google.gson.JsonElement;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;

import java.io.InputStream;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;

/** Timings shared by both sides. Lives outside assets/ so that a dedicated server can read it. */
public final class AnimCatalog {
    private static final Map<String, AnimDef> ALL = load();

    private AnimCatalog() {
    }

    public static AnimDef get(String name) {
        return ALL.get(name);
    }

    public static Map<String, AnimDef> all() {
        return ALL;
    }

    private static Map<String, AnimDef> load() {
        Map<String, AnimDef> out = new LinkedHashMap<>();
        try (InputStream in = AnimCatalog.class.getResourceAsStream("/tls_body_animations/manifest.json")) {
            if (in == null) {
                throw new IllegalStateException("manifest.json is missing from the jar");
            }
            JsonObject root = JsonParser.parseReader(new InputStreamReader(in, StandardCharsets.UTF_8)).getAsJsonObject().getAsJsonObject("animations");
            for (Map.Entry<String, JsonElement> e : root.entrySet()) {
                out.put(e.getKey(), parse(e.getKey(), e.getValue().getAsJsonObject()));
            }
        } catch (Exception e) {
            throw new IllegalStateException("Broken animation manifest", e);
        }
        return Collections.unmodifiableMap(out);
    }

    private static AnimDef parse(String name, JsonObject o) {
        Set<String> additive = new HashSet<>();
        o.getAsJsonArray("additive").forEach(x -> additive.add(x.getAsString()));
        List<AnimDef.Cue> cues = new ArrayList<>();
        for (JsonElement x : o.getAsJsonArray("sounds")) {
            JsonArray a = x.getAsJsonArray();
            cues.add(new AnimDef.Cue(a.get(0).getAsInt(), a.get(1).getAsString(), a.get(2).getAsFloat(), a.get(3).getAsFloat()));
        }
        cues.sort((a, b) -> Integer.compare(a.tick(), b.tick()));
        return new AnimDef(name, o.get("ticks").getAsInt(), o.get("loop").getAsBoolean(),
                AnimDef.Layer.valueOf(o.get("layer").getAsString().toUpperCase(Locale.ROOT)), o.get("fp").getAsBoolean(),
                o.get("cam_pitch").getAsFloat(), o.get("slow").getAsFloat(), o.get("full_body").getAsBoolean(), Set.copyOf(additive), List.copyOf(cues),
                o.has("prop_r") ? o.get("prop_r").getAsString() : null, o.has("prop_l") ? o.get("prop_l").getAsString() : null,
                o.has("ref_speed") ? o.get("ref_speed").getAsFloat() : 0f);
    }
}
