package com.thelostsoul.bodyanims.client;

import com.thelostsoul.bodyanims.AnimDef;
import com.thelostsoul.bodyanims.BodyAnims;
import dev.kosmx.playerAnim.api.TransformType;
import dev.kosmx.playerAnim.api.layered.IAnimation;
import dev.kosmx.playerAnim.api.layered.KeyframeAnimationPlayer;
import dev.kosmx.playerAnim.api.layered.modifier.MirrorModifier;
import dev.kosmx.playerAnim.core.data.KeyframeAnimation;
import dev.kosmx.playerAnim.core.util.Vec3f;
import dev.kosmx.playerAnim.minecraftApi.PlayerAnimationRegistry;

/**
 * One playing animation with its own speed and mirroring, so that a cross-fade never changes the clip that is
 * fading out. Bones listed as additive in the manifest are added to the pose below instead of replacing it.
 */
final class Clip implements IAnimation {
    private static final Vec3f HIDDEN = new Vec3f(1.0E-4f, 1.0E-4f, 1.0E-4f);

    final AnimDef def;
    final boolean mirror;
    final float strength;
    final boolean hideItems;
    float speed;
    boolean firstPerson;
    /** Debug clips are not known to the server: they play their own sounds and are not stopped by it. */
    boolean local;
    private int cue;
    private KeyframeAnimationPlayer player;
    private float frameDelta, shifted;

    private Clip(AnimDef def, KeyframeAnimation data, int tick, boolean mirror, float speed, float strength, boolean firstPerson) {
        this.def = def;
        this.player = new KeyframeAnimationPlayer(data, tick);
        this.mirror = mirror;
        this.speed = speed;
        this.strength = strength;
        this.firstPerson = firstPerson;
        this.hideItems = def.hasProp() || PropLayer.movesHeldItem(def) || def.name().equals("action_loot_container");
    }

    /** Null if a resource pack or a broken file has removed the animation. */
    static Clip create(AnimDef def, boolean mirror, float speed, float strength, float progress, boolean firstPerson) {
        boolean fp = firstPerson && def.firstPerson();
        KeyframeAnimation data = data(def, fp);
        return data == null ? null : new Clip(def, data, (int) progress, mirror, speed, strength, fp);
    }

    private static KeyframeAnimation data(AnimDef def, boolean fp) {
        return PlayerAnimationRegistry.getAnimation(BodyAnims.id(fp ? def.name() + "_fp" : def.name())) instanceof KeyframeAnimation k ? k : null;
    }

    /** Same moment, other choreography: used when the camera is switched in the middle of an action. */
    void setFirstPerson(boolean fp) {
        fp &= def.firstPerson();
        if (fp != firstPerson) {
            KeyframeAnimation data = data(def, fp);
            if (data != null) {
                firstPerson = fp;
                player = new KeyframeAnimationPlayer(data, player.getTick());
            }
        }
    }

    int tickIndex() {
        return player.getTick();
    }

    AnimDef.Cue nextCue() {
        if (cue < def.sounds().size() && def.sounds().get(cue).tick() <= player.getTick()) {
            return def.sounds().get(cue++);
        }
        return null;
    }

    @Override
    public boolean isActive() {
        return player.isActive();
    }

    @Override
    public void tick() {
        float d = 1f - frameDelta;
        frameDelta = 0f;
        step(d);
    }

    @Override
    public void setupAnim(float tickDelta) {
        float d = tickDelta - frameDelta;
        frameDelta = tickDelta;
        step(d);
    }

    private void step(float d) {
        float t = d * speed + shifted;
        while (t > 1f) {
            t--;
            player.tick();
        }
        player.setupAnim(t);
        shifted = t;
    }

    @Override
    public Vec3f get3DTransform(String bone, TransformType type, float tickDelta, Vec3f base) {
        if (type == TransformType.SCALE) {
            return hideItems && bone.endsWith("Item") ? HIDDEN : base;
        }
        String source = mirror ? MirrorModifier.mirrorMap.getOrDefault(bone, bone) : bone;
        if (def.additive().contains(source)) {
            Vec3f rest = rest(source, type);
            Vec3f delta = player.get3DTransform(source, type, tickDelta, rest).subtract(rest).scale(strength);
            return base.add(mirror ? flip(delta, type) : delta);
        }
        return mirror ? flip(player.get3DTransform(source, type, tickDelta, flip(base, type)), type) : player.get3DTransform(source, type, tickDelta, base);
    }

    private static Vec3f rest(String bone, TransformType type) {
        if (type != TransformType.POSITION) {
            return Vec3f.ZERO;
        }
        return switch (bone) {
            case "rightArm" -> new Vec3f(-5f, 2f, 0f);
            case "leftArm" -> new Vec3f(5f, 2f, 0f);
            case "rightLeg" -> new Vec3f(-1.9f, 12f, 0.1f);
            case "leftLeg" -> new Vec3f(1.9f, 12f, 0.1f);
            default -> Vec3f.ZERO;
        };
    }

    private static Vec3f flip(Vec3f v, TransformType type) {
        return switch (type) {
            case POSITION -> new Vec3f(-v.getX(), v.getY(), v.getZ());
            case ROTATION -> new Vec3f(v.getX(), -v.getY(), -v.getZ());
            case BEND -> new Vec3f(v.getX(), -v.getY(), v.getZ());
            default -> v;
        };
    }
}
