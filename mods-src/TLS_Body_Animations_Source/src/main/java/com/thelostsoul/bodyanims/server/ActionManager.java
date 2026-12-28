package com.thelostsoul.bodyanims.server;

import com.thelostsoul.bodyanims.AnimCatalog;
import com.thelostsoul.bodyanims.AnimDef;
import com.thelostsoul.bodyanims.BodyAnims;
import com.thelostsoul.bodyanims.BodyPart;
import com.thelostsoul.bodyanims.Config;
import com.thelostsoul.bodyanims.ModContent;
import com.thelostsoul.bodyanims.bridge.Bridges;
import com.thelostsoul.bodyanims.net.Payloads;
import net.minecraft.core.Holder;
import net.minecraft.resources.ResourceLocation;
import net.minecraft.server.level.ServerPlayer;
import net.minecraft.sounds.SoundSource;
import net.minecraft.util.Mth;
import net.minecraft.world.entity.ai.attributes.Attribute;
import net.minecraft.world.entity.ai.attributes.AttributeInstance;
import net.minecraft.world.entity.ai.attributes.AttributeModifier;
import net.minecraft.world.entity.ai.attributes.Attributes;
import net.minecraft.world.item.ItemStack;
import net.neoforged.neoforge.network.PacketDistributor;

import java.util.HashMap;
import java.util.Map;
import java.util.UUID;

/** Owns the action of every player: timing, key-frame sounds, slowdown and interruption. Server thread only. */
public final class ActionManager {
    /** What keeps an action alive besides its own length. */
    public enum Bond {
        NONE, ITEM_USE, CONTAINER, SCREEN
    }

    private static final class Active {
        AnimDef def;
        boolean mirror;
        float speed;
        long start;
        int cue;
        Bond bond;
        ItemStack held;
        BodyPart part;
        int airTicks;

        float progress(long now) {
            return (now - start) * speed;
        }
    }

    private static final ResourceLocation SLOW = BodyAnims.id("action_slow"), NO_JUMP = BodyAnims.id("action_no_jump"), STAGGER = BodyAnims.id("landing_stagger");
    private static final int SCREEN_TIMEOUT = 20 * 60 * 5;
    private static final Map<UUID, Active> ACTIVE = new HashMap<>();
    private static final Map<UUID, Long> STAGGER_UNTIL = new HashMap<>();

    private ActionManager() {
    }

    /** @param duration ticks the action should take, or 0 for the length of the animation */
    public static boolean start(ServerPlayer p, String anim, boolean mirror, int duration, Bond bond, BodyPart part) {
        AnimDef def = AnimCatalog.get(anim);
        if (def == null || blocked(p, def)) {
            return false;
        }
        Active a = new Active();
        a.def = def;
        a.mirror = mirror;
        a.speed = duration <= 0 || def.loop() ? 1f : Mth.clamp(def.ticks() / (float) duration, 0.5f, 2f);
        a.start = p.level().getGameTime();
        a.bond = bond;
        a.held = p.getMainHandItem().copy();
        a.part = part;
        ACTIVE.put(p.getUUID(), a);
        applySlow(p, a);
        PacketDistributor.sendToPlayersTrackingEntityAndSelf(p, new Payloads.Play(p.getId(), anim, mirror, a.speed, 0f));
        return true;
    }

    private static boolean blocked(ServerPlayer p, AnimDef def) {
        return !p.isAlive() || p.isSpectator() || p.isSleeping() || p.isFallFlying() || p.isVisuallySwimming() || p.isAutoSpinAttack()
                || p.isPassenger() && def.fullBody() || p.getAbilities().flying && def.fullBody()
                || Bridges.gunBusy(p) || Bridges.loadingMagazine(p) || Bridges.parkour(p) || unconscious(p);
    }

    private static boolean unconscious(ServerPlayer p) {
        return (BodyStates.flags(p) & BodyStates.DOWN) != 0;
    }

    private static void applySlow(ServerPlayer p, Active a) {
        // an item in use already slows vanilla movement to 20 %, so the upper-body clips need nothing on top of it
        boolean vanilla = a.bond == Bond.ITEM_USE && !a.def.fullBody();
        float slow = Config.SLOWDOWN.get() && !vanilla ? a.def.slow() : 0f;
        modifier(p, Attributes.MOVEMENT_SPEED, SLOW, slow);
        modifier(p, Attributes.JUMP_STRENGTH, NO_JUMP, slow > 0.8f ? 1f : 0f);
        if (slow > 0) {
            p.setSprinting(false);
        }
    }

    private static void modifier(ServerPlayer p, Holder<Attribute> attribute, ResourceLocation id, float reduce) {
        AttributeInstance inst = p.getAttribute(attribute);
        if (inst == null) {
            return;
        }
        if (reduce > 0) {
            inst.addOrUpdateTransientModifier(new AttributeModifier(id, -reduce, AttributeModifier.Operation.ADD_MULTIPLIED_TOTAL));
        } else {
            inst.removeModifier(id);
        }
    }

    static void stagger(ServerPlayer p, float slow, int ticks) {
        if (Config.SLOWDOWN.get()) {
            modifier(p, Attributes.MOVEMENT_SPEED, STAGGER, slow);
            STAGGER_UNTIL.put(p.getUUID(), p.level().getGameTime() + ticks);
        }
    }

    static void tick(ServerPlayer p) {
        long now = p.level().getGameTime();
        Long until = STAGGER_UNTIL.get(p.getUUID());
        if (until != null && now >= until) {
            STAGGER_UNTIL.remove(p.getUUID());
            modifier(p, Attributes.MOVEMENT_SPEED, STAGGER, 0f);
        }
        Active a = ACTIVE.get(p.getUUID());
        if (a == null) {
            return;
        }
        float t = a.progress(now);
        a.airTicks = p.onGround() ? 0 : a.airTicks + 1;
        boolean broken = blocked(p, a.def) || a.def.fullBody() && a.airTicks > 6 || switch (a.bond) {
            case ITEM_USE -> !p.isUsingItem();
            case CONTAINER -> p.containerMenu == p.inventoryMenu;
            case SCREEN -> now - a.start > SCREEN_TIMEOUT || !ItemStack.isSameItem(a.held, p.getMainHandItem());
            // the item may have been used up, but swapping to another one ends the treatment
            case NONE -> a.def.hasProp() && !p.getMainHandItem().isEmpty() && !ItemStack.isSameItem(a.held, p.getMainHandItem());
        };
        if (broken) {
            stop(p);
            return;
        }
        while (a.cue < a.def.sounds().size() && a.def.sounds().get(a.cue).tick() <= t) {
            AnimDef.Cue c = a.def.sounds().get(a.cue++);
            if (Config.SOUNDS.get()) {
                float pitch = c.pitch() * (0.96f + 0.08f * p.getRandom().nextFloat());
                p.level().playSound(null, p.getX(), p.getY() + 1.0, p.getZ(), ModContent.sound(c.sound()), SoundSource.PLAYERS, c.volume(), pitch);
            }
        }
        if (t >= a.def.ticks()) {
            if (a.def.loop()) {
                a.start = now;
                a.cue = 0;
            } else {
                finish(p);             // clients end a one-shot clip by themselves
            }
        }
    }

    private static void finish(ServerPlayer p) {
        ACTIVE.remove(p.getUUID());
        modifier(p, Attributes.MOVEMENT_SPEED, SLOW, 0f);
        modifier(p, Attributes.JUMP_STRENGTH, NO_JUMP, 0f);
    }

    public static void stop(ServerPlayer p) {
        if (ACTIVE.containsKey(p.getUUID())) {
            finish(p);
            PacketDistributor.sendToPlayersTrackingEntityAndSelf(p, new Payloads.Stop(p.getId()));
        }
    }

    static void stopIf(ServerPlayer p, Bond bond) {
        Active a = ACTIVE.get(p.getUUID());
        if (a != null && a.bond == bond) {
            stop(p);
        }
    }

    /** The item was used up: the clip plays its last ticks on its own. */
    static void releaseUse(ServerPlayer p) {
        Active a = ACTIVE.get(p.getUUID());
        if (a != null && a.bond == Bond.ITEM_USE) {
            if (a.def.loop()) {
                stop(p);
            } else {
                a.bond = Bond.NONE;
            }
        }
    }

    public static void endScreenLoop(ServerPlayer p) {
        stopIf(p, Bond.SCREEN);
    }

    public static BodyPart takeTreatedPart(ServerPlayer p) {
        Active a = ACTIVE.get(p.getUUID());
        return a == null ? null : a.part;
    }

    /** Name of the running action, or null. */
    public static String current(ServerPlayer p) {
        Active a = ACTIVE.get(p.getUUID());
        return a == null ? null : a.def.name();
    }

    static boolean isActive(ServerPlayer p) {
        return ACTIVE.containsKey(p.getUUID());
    }

    static void sendTo(ServerPlayer target, ServerPlayer viewer) {
        Active a = ACTIVE.get(target.getUUID());
        if (a != null) {
            PacketDistributor.sendToPlayer(viewer, new Payloads.Play(target.getId(), a.def.name(), a.mirror, a.speed, a.progress(target.level().getGameTime())));
        }
    }

    static void forget(ServerPlayer p) {
        finish(p);
        STAGGER_UNTIL.remove(p.getUUID());
        modifier(p, Attributes.MOVEMENT_SPEED, STAGGER, 0f);
    }

    static void clear() {
        ACTIVE.clear();
        STAGGER_UNTIL.clear();
    }
}
