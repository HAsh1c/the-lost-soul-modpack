package com.thelostsoul.bodyanims.server;

import com.thelostsoul.bodyanims.AnimCatalog;
import com.thelostsoul.bodyanims.AnimDef;
import com.thelostsoul.bodyanims.BodyPart;
import com.thelostsoul.bodyanims.Config;
import com.thelostsoul.bodyanims.ModContent;
import com.thelostsoul.bodyanims.bridge.Bridges;
import net.minecraft.server.level.ServerPlayer;
import net.minecraft.sounds.SoundSource;
import net.minecraft.tags.DamageTypeTags;
import net.minecraft.util.Mth;
import net.minecraft.world.damagesource.DamageSource;
import net.minecraft.world.entity.Entity;
import net.minecraft.world.phys.Vec3;

import java.util.HashMap;
import java.util.Map;
import java.util.UUID;

public final class HitReactions {
    private static final Map<UUID, Long> LAST = new HashMap<>();
    private static final Map<UUID, float[]> FALL = new HashMap<>();      // distance, game time

    private HitReactions() {
    }

    static void falling(ServerPlayer p, float distance) {
        FALL.put(p.getUUID(), new float[]{distance, p.tickCount});
    }

    /** @param part injured part, or null to derive it from the direction of the attack */
    public static void hit(ServerPlayer p, DamageSource source, float amount, BodyPart part) {
        if (!p.isAlive() || amount <= 0) {
            return;
        }
        if (amount >= Config.INTERRUPT_DAMAGE.get()) {
            ActionManager.stop(p);
        }
        if (Bridges.parkour(p) || (BodyStates.flags(p) & BodyStates.DOWN) != 0) {
            return;
        }
        if (source.is(DamageTypeTags.IS_FALL)) {
            float[] f = FALL.remove(p.getUUID());
            if (f != null && Math.abs(p.tickCount - f[1]) <= 2 && f[0] > Config.HARD_LANDING_HEIGHT.get() && Config.HARD_LANDING.get()) {
                AnimDef def = AnimCatalog.get("move_hard_landing");
                Treatments.impact(p, def, p.getRandom().nextBoolean(), 1f);
                ActionManager.stagger(p, def.slow(), def.ticks() - 6);
                if (Config.SOUNDS.get()) {
                    AnimDef.Cue thud = def.sounds().get(0);
                    p.level().playSound(null, p, ModContent.sound(thud.sound()), SoundSource.PLAYERS, thud.volume(), thud.pitch());
                }
                return;
            }
            part = BodyPart.LEFT_LEG;
        }
        Vec3 from = source.getSourcePosition();
        // bleeding, poison, hunger or cold hurt without a blow
        if (!Config.HITS.get() || from == null && !source.is(DamageTypeTags.IS_FALL) && !source.is(DamageTypeTags.IS_EXPLOSION)) {
            return;
        }
        long now = p.level().getGameTime();
        Long last = LAST.get(p.getUUID());
        if (last != null && now - last < 4 && now >= last) {
            return;
        }
        LAST.put(p.getUUID(), now);
        float side = from == null ? 0 : side(p, from);                // -1 left .. 1 right
        if (part == null) {
            part = guess(p, source, side);
        }
        String anim = switch (part) {
            case HEAD -> "hit_head";
            case BODY -> "hit_torso";
            case LEFT_ARM -> "hit_left_arm";
            case RIGHT_ARM -> "hit_right_arm";
            default -> "hit_legs";
        };
        // head and torso clips are authored for a blow from the right
        boolean mirror = switch (part) {
            case HEAD, BODY -> side < 0;
            case RIGHT_LEG -> true;
            default -> false;
        };
        Treatments.impact(p, AnimCatalog.get(anim), mirror, Mth.clamp(0.55f + amount * 0.09f, 0.55f, 1.15f));
    }

    private static float side(ServerPlayer p, Vec3 from) {
        Vec3 d = from.subtract(p.position());
        float yaw = p.yBodyRot * Mth.DEG_TO_RAD;
        double right = -d.x * Mth.cos(yaw) - d.z * Mth.sin(yaw);
        double len = Math.sqrt(d.x * d.x + d.z * d.z);
        return len < 1.0E-3 ? 0f : (float) (right / len);
    }

    private static BodyPart guess(ServerPlayer p, DamageSource source, float side) {
        Entity direct = source.getDirectEntity();
        double h = direct == null ? 0.6 : (direct == source.getEntity() ? direct.getEyeY() - 0.35 : direct.getY(0.5));
        double rel = direct == null ? h : (h - p.getY()) / Math.max(0.1, p.getBbHeight());
        if (rel > 0.82) {
            return BodyPart.HEAD;
        }
        if (rel < 0.4) {
            return side > 0 ? BodyPart.RIGHT_LEG : BodyPart.LEFT_LEG;
        }
        if (Math.abs(side) > 0.6f) {
            return side > 0 ? BodyPart.RIGHT_ARM : BodyPart.LEFT_ARM;
        }
        return BodyPart.BODY;
    }

    static void forget(ServerPlayer p) {
        LAST.remove(p.getUUID());
        FALL.remove(p.getUUID());
    }

    static void clear() {
        LAST.clear();
        FALL.clear();
    }
}
