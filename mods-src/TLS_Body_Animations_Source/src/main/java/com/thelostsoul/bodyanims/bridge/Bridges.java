package com.thelostsoul.bodyanims.bridge;

import com.thelostsoul.bodyanims.BodyAnims;
import com.thelostsoul.bodyanims.BodyPart;
import net.minecraft.server.level.ServerPlayer;
import net.minecraft.world.entity.LivingEntity;
import net.minecraft.world.entity.player.Player;
import net.minecraft.world.item.ItemStack;
import net.neoforged.fml.ModList;

import java.util.function.Supplier;

/**
 * The only door to other mods. Each *Bridge class is compiled against the real API and is loaded only if
 * its mod is present; a changed API switches that one bridge off instead of crashing the game.
 */
public final class Bridges {
    private static final class Link {
        private final String modId;
        private boolean on;
        private int errors;

        Link(String modId) {
            this.modId = modId;
        }

        <T> T call(Supplier<T> body, T fallback) {
            if (!on) {
                return fallback;
            }
            try {
                return body.get();
            } catch (LinkageError e) {
                on = false;
                BodyAnims.LOG.warn("Integration with {} is off: its API has changed", modId, e);
            } catch (RuntimeException e) {
                if (errors++ == 0) {
                    BodyAnims.LOG.warn("Integration with {} failed", modId, e);
                }
                on = errors < 50;
            }
            return fallback;
        }
    }

    private static final Link FIRST_AID = new Link("firstaid"), THIRST = new Link("thirst"), TACZ = new Link("tacz"), PARCOOL = new Link("parcool");

    private Bridges() {
    }

    public static void init() {
        for (Link l : new Link[]{FIRST_AID, THIRST, TACZ, PARCOOL}) {
            l.on = ModList.get().isLoaded(l.modId);
        }
        FIRST_AID.call(() -> {
            FirstAidBridge.registerEvents();
            return true;
        }, false);
    }

    /** Mods whose bridge is alive, i.e. present and not switched off by an error. */
    public static String alive() {
        StringBuilder s = new StringBuilder();
        for (Link l : new Link[]{FIRST_AID, THIRST, TACZ, PARCOOL}) {
            s.append(l.on && l.errors == 0 ? l.modId + ' ' : "");
        }
        return s.toString().trim();
    }

    public static boolean hasFirstAid() {
        return FIRST_AID.on;
    }

    /** Null without FirstAid. */
    public static Injuries injuries(Player p) {
        return FIRST_AID.call(() -> FirstAidBridge.read(p), null);
    }

    /** Reports every part on which a FirstAid item has just been applied. */
    public static void pollHealers(ServerPlayer p) {
        FIRST_AID.call(() -> {
            FirstAidBridge.pollHealers(p);
            return true;
        }, false);
    }

    public static void forget(ServerPlayer p) {
        FIRST_AID.call(() -> {
            FirstAidBridge.forget(p);
            return true;
        }, false);
    }

    public static boolean healPart(ServerPlayer p, BodyPart part, float amount) {
        return FIRST_AID.call(() -> FirstAidBridge.heal(p, part, amount), false);
    }

    public static boolean relievePain(ServerPlayer p) {
        return FIRST_AID.call(() -> FirstAidBridge.relievePain(p), false);
    }

    /** 0..20, or 20 when there is no thirst mod. */
    public static int thirst(Player p) {
        return THIRST.call(() -> ThirstBridge.level(p), 20);
    }

    public static boolean isDrink(ItemStack s) {
        return THIRST.call(() -> ThirstBridge.isDrink(s), false);
    }

    public static boolean holdsGun(LivingEntity e) {
        return TACZ.call(() -> TaczBridge.holdsGun(e), false);
    }

    /** Aiming, shooting or reloading. */
    public static boolean gunBusy(LivingEntity e) {
        return TACZ.call(() -> TaczBridge.busy(e), false);
    }

    public static boolean parkour(Player p) {
        return PARCOOL.call(() -> ParCoolBridge.busy(p), false);
    }

    /** Client only: ParCool is still blending one of its own animations. */
    public static boolean parkourAnimating(Player p) {
        return PARCOOL.call(() -> ParCoolClientBridge.animating(p), false);
    }

    /** Magazines are loaded with their own animation layer (1260), nothing of ours may cover it. */
    public static boolean loadingMagazine(LivingEntity e) {
        return e.isUsingItem() && e.getUseItem().getItemHolder().unwrapKey().map(k -> k.location().getNamespace().equals("tls_magazines")).orElse(false);
    }
}
