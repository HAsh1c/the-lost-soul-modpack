package com.thelostsoul.bodyanims.server;

import com.thelostsoul.bodyanims.BodyPart;
import com.thelostsoul.bodyanims.Config;
import com.thelostsoul.bodyanims.bridge.Bridges;
import com.thelostsoul.bodyanims.bridge.Injuries;
import com.thelostsoul.bodyanims.net.Payloads;
import net.minecraft.server.level.ServerPlayer;
import net.neoforged.neoforge.network.PacketDistributor;

import java.util.HashMap;
import java.util.Map;
import java.util.UUID;

/** Condition of the body as bit flags; the clients turn it into movement animations on their own. */
public final class BodyStates {
    public static final int LIMP_LEFT = 1, LIMP_RIGHT = 2, TORSO = 4, EXHAUSTED = 8, TREMOR = 16, SHOCK = 32, DOWN = 64;
    private static final int PERIOD = 5;

    private static final class Entry {
        int flags;
        boolean dirty;
        int fatigue;            // grows while sprinting, melts away at rest
        boolean winded;
    }

    private static final Map<UUID, Entry> ALL = new HashMap<>();

    private BodyStates() {
    }

    public static int flags(ServerPlayer p) {
        Entry e = ALL.get(p.getUUID());
        return e == null ? 0 : e.flags;
    }

    static void tick(ServerPlayer p) {
        if ((p.tickCount + p.getId()) % PERIOD != 0) {
            return;
        }
        Entry e = ALL.computeIfAbsent(p.getUUID(), k -> new Entry());
        int now = compute(p, e);
        if (now != e.flags || e.dirty) {
            e.dirty = false;
            e.flags = now;
            PacketDistributor.sendToPlayersTrackingEntityAndSelf(p, new Payloads.State(p.getId(), now));
        }
    }

    private static int compute(ServerPlayer p, Entry e) {
        Injuries inj = Bridges.injuries(p);
        int f = inj != null && inj.unconscious() ? DOWN : 0;           // always sent: it silences every layer
        if (!Config.STATES.get() || !p.isAlive() || p.isCreative() || p.isSpectator()) {
            return f;
        }
        int limit = Config.SPRINT_TICKS.get();
        e.fatigue = p.isSprinting() ? Math.min(limit + 100, e.fatigue + PERIOD) : Math.max(0, e.fatigue - PERIOD * 3);
        e.winded = e.fatigue >= limit || e.winded && e.fatigue > limit / 3;
        if (e.winded || p.getFoodData().getFoodLevel() <= Config.LOW_FOOD.get() || Bridges.thirst(p) <= Config.LOW_THIRST.get()) {
            f |= EXHAUSTED;
        }
        if (inj != null) {
            float limp = Config.LIMP_THRESHOLD.get().floatValue();
            f |= inj.ratio(BodyPart.LEFT_LEG) < limp ? LIMP_LEFT : 0;
            f |= inj.ratio(BodyPart.RIGHT_LEG) < limp ? LIMP_RIGHT : 0;
            f |= inj.ratio(BodyPart.BODY) < Config.TORSO_THRESHOLD.get() ? TORSO : 0;
            f |= inj.pain() >= Config.TREMOR_PAIN.get() ? TREMOR : 0;
            f |= inj.critical() ? SHOCK : 0;
        } else {
            float hp = p.getHealth() / p.getMaxHealth();
            f |= hp < 0.35f ? LIMP_LEFT : 0;
            f |= hp < 0.25f ? TORSO : 0;
            f |= hp < 0.2f ? TREMOR : 0;
            f |= hp < 0.1f ? SHOCK : 0;
        }
        return f;
    }

    static void sendTo(ServerPlayer target, ServerPlayer viewer) {
        PacketDistributor.sendToPlayer(viewer, new Payloads.State(target.getId(), flags(target)));
    }

    /** New entity on the clients (login, respawn, dimension): send the flags again even if they are unchanged. */
    static void resend(ServerPlayer p) {
        Entry e = ALL.get(p.getUUID());
        if (e != null) {
            e.dirty = true;
        }
    }

    static void forget(ServerPlayer p) {
        ALL.remove(p.getUUID());
    }

    static void clear() {
        ALL.clear();
    }
}
