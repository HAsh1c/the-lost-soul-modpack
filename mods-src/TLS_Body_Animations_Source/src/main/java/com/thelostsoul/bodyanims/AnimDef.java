package com.thelostsoul.bodyanims;

import java.util.List;
import java.util.Set;

/** One entry of manifest.json, written by scripts/generate_animations.py together with the animation itself. */
public record AnimDef(String name, int ticks, boolean loop, Layer layer, boolean firstPerson, float camPitch, float slow, boolean fullBody,
                      Set<String> additive, List<Cue> sounds, String propRight, String propLeft, float refSpeed) {

    public enum Layer {
        STATE(850), TREMOR(860), ACTION(1320), IMPACT(1450);

        public final int priority;

        Layer(int priority) {
            this.priority = priority;
        }
    }

    public record Cue(int tick, String sound, float volume, float pitch) {
    }

    public boolean hasProp() {
        return propRight != null || propLeft != null;
    }
}
