package com.thelostsoul.bodyanims.server;

import com.thelostsoul.bodyanims.AnimCatalog;
import com.thelostsoul.bodyanims.Config;
import com.thelostsoul.bodyanims.ModContent;
import com.thelostsoul.bodyanims.bridge.Bridges;
import com.thelostsoul.bodyanims.server.ActionManager.Bond;
import net.minecraft.core.BlockPos;
import net.minecraft.server.level.ServerPlayer;
import net.minecraft.world.Container;
import net.minecraft.world.InteractionHand;
import net.minecraft.world.entity.HumanoidArm;
import net.minecraft.world.level.block.entity.AbstractFurnaceBlockEntity;
import net.minecraft.world.level.block.entity.BlockEntity;
import net.minecraft.world.level.block.entity.BrewingStandBlockEntity;
import net.neoforged.bus.api.EventPriority;
import net.neoforged.bus.api.SubscribeEvent;
import net.neoforged.neoforge.capabilities.Capabilities;
import net.neoforged.neoforge.event.entity.living.LivingDamageEvent;
import net.neoforged.neoforge.event.entity.living.LivingDeathEvent;
import net.neoforged.neoforge.event.entity.living.LivingEntityUseItemEvent;
import net.neoforged.neoforge.event.entity.living.LivingFallEvent;
import net.neoforged.neoforge.event.entity.player.ItemEntityPickupEvent;
import net.neoforged.neoforge.event.entity.player.PlayerContainerEvent;
import net.neoforged.neoforge.event.entity.player.PlayerEvent;
import net.neoforged.neoforge.event.entity.player.PlayerInteractEvent;
import net.neoforged.neoforge.event.server.ServerStoppedEvent;
import net.neoforged.neoforge.event.tick.PlayerTickEvent;

import java.util.HashMap;
import java.util.Map;
import java.util.UUID;

/** Game events of the server side only; every handler filters by ServerPlayer. */
public final class ServerEvents {
    private record Click(BlockPos pos, int tick) {
    }

    private static final Map<UUID, Click> CLICKED = new HashMap<>();
    private static final Map<UUID, Integer> PICKED = new HashMap<>();

    private ServerEvents() {
    }

    @SubscribeEvent
    static void tick(PlayerTickEvent.Post e) {
        if (e.getEntity() instanceof ServerPlayer p) {
            BodyStates.tick(p);
            ActionManager.tick(p);
            Bridges.pollHealers(p);
        }
    }

    // ---- items
    @SubscribeEvent(priority = EventPriority.LOWEST)
    static void useStart(LivingEntityUseItemEvent.Start e) {
        if (e.getEntity() instanceof ServerPlayer p && e.getDuration() > 0) {
            Treatments.useStarted(p, e.getItem(), e.getHand() == null ? InteractionHand.MAIN_HAND : e.getHand(), e.getDuration());
        }
    }

    @SubscribeEvent
    static void useStop(LivingEntityUseItemEvent.Stop e) {
        if (e.getEntity() instanceof ServerPlayer p) {
            ActionManager.stopIf(p, Bond.ITEM_USE);
        }
    }

    @SubscribeEvent
    static void useFinish(LivingEntityUseItemEvent.Finish e) {
        if (e.getEntity() instanceof ServerPlayer p) {
            ActionManager.releaseUse(p);
        }
    }

    @SubscribeEvent(priority = EventPriority.LOWEST)
    static void rightClickItem(PlayerInteractEvent.RightClickItem e) {
        if (e.getEntity() instanceof ServerPlayer p && Config.TERMINAL.get() && e.getItemStack().is(ModContent.TERMINALS)) {
            // authored for a device in the left hand and a tapping right one
            boolean mirror = p.getMainArm() == HumanoidArm.LEFT;
            ActionManager.start(p, "action_terminal_use", mirror, 0, Bond.SCREEN, null);
        }
    }

    // ---- containers
    @SubscribeEvent(priority = EventPriority.LOWEST)
    static void rightClickBlock(PlayerInteractEvent.RightClickBlock e) {
        if (e.getEntity() instanceof ServerPlayer p) {
            CLICKED.put(p.getUUID(), new Click(e.getPos(), p.tickCount));
        }
    }

    @SubscribeEvent
    static void containerOpen(PlayerContainerEvent.Open e) {
        if (!(e.getEntity() instanceof ServerPlayer p) || !Config.LOOT.get()) {
            return;
        }
        Click c = CLICKED.remove(p.getUUID());
        if (c == null || p.tickCount - c.tick > 2 || c.pos.getY() > p.getY() + 1.2) {
            return;                                  // not a block, or too high to kneel at
        }
        BlockEntity be = p.level().getBlockEntity(c.pos);
        boolean storage = be instanceof Container && !(be instanceof AbstractFurnaceBlockEntity) && !(be instanceof BrewingStandBlockEntity)
                || !(be instanceof Container) && be != null && p.level().getCapability(Capabilities.ItemHandler.BLOCK, c.pos, null) != null;
        if (storage) {
            ActionManager.start(p, "action_loot_container", false, 0, Bond.CONTAINER, null);
        }
    }

    @SubscribeEvent
    static void containerClose(PlayerContainerEvent.Close e) {
        if (e.getEntity() instanceof ServerPlayer p) {
            ActionManager.stopIf(p, Bond.CONTAINER);
        }
    }

    @SubscribeEvent
    static void pickup(ItemEntityPickupEvent.Post e) {
        if (!(e.getPlayer() instanceof ServerPlayer p) || !Config.PICKUP.get() || e.getItemEntity().getY() > p.getY() + 0.8) {
            return;
        }
        Integer last = PICKED.get(p.getUUID());
        boolean soon = last != null && p.tickCount >= last && p.tickCount - last < 40;
        if (!soon && p.onGround() && !p.isSprinting() && !ActionManager.isActive(p) && !p.isUsingItem() && !Bridges.gunBusy(p) && !Bridges.parkour(p)) {
            PICKED.put(p.getUUID(), p.tickCount);
            Treatments.impact(p, AnimCatalog.get("action_pickup_low"), p.getMainArm() == HumanoidArm.LEFT, 1f);
        }
    }

    // ---- damage
    @SubscribeEvent(priority = EventPriority.LOWEST)
    static void fall(LivingFallEvent e) {
        if (e.getEntity() instanceof ServerPlayer p && !e.isCanceled()) {
            HitReactions.falling(p, e.getDistance());
        }
    }

    /** With FirstAid the event of its damage model is used instead: it knows the exact part. */
    @SubscribeEvent(priority = EventPriority.LOWEST)
    static void damaged(LivingDamageEvent.Post e) {
        if (e.getEntity() instanceof ServerPlayer p && !Bridges.hasFirstAid()) {
            HitReactions.hit(p, e.getSource(), e.getNewDamage(), null);
        }
    }

    @SubscribeEvent
    static void death(LivingDeathEvent e) {
        if (e.getEntity() instanceof ServerPlayer p) {
            ActionManager.stop(p);
        }
    }

    // ---- synchronisation
    @SubscribeEvent
    static void startTracking(PlayerEvent.StartTracking e) {
        if (e.getTarget() instanceof ServerPlayer target && e.getEntity() instanceof ServerPlayer viewer) {
            BodyStates.sendTo(target, viewer);
            ActionManager.sendTo(target, viewer);
        }
    }

    @SubscribeEvent
    static void respawn(PlayerEvent.PlayerRespawnEvent e) {
        reset(e);
    }

    @SubscribeEvent
    static void dimension(PlayerEvent.PlayerChangedDimensionEvent e) {
        reset(e);
    }

    private static void reset(PlayerEvent e) {
        if (e.getEntity() instanceof ServerPlayer p) {
            ActionManager.stop(p);
            BodyStates.resend(p);
        }
    }

    @SubscribeEvent
    static void logout(PlayerEvent.PlayerLoggedOutEvent e) {
        if (e.getEntity() instanceof ServerPlayer p) {
            ActionManager.forget(p);
            BodyStates.forget(p);
            HitReactions.forget(p);
            Bridges.forget(p);
            CLICKED.remove(p.getUUID());
            PICKED.remove(p.getUUID());
        }
    }

    @SubscribeEvent
    static void stopped(ServerStoppedEvent e) {
        ActionManager.clear();
        BodyStates.clear();
        HitReactions.clear();
        CLICKED.clear();
        PICKED.clear();
    }
}
