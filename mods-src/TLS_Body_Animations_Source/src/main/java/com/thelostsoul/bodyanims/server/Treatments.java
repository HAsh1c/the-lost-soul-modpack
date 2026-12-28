package com.thelostsoul.bodyanims.server;

import com.thelostsoul.bodyanims.AnimDef;
import com.thelostsoul.bodyanims.BodyPart;
import com.thelostsoul.bodyanims.Config;
import com.thelostsoul.bodyanims.MedKind;
import com.thelostsoul.bodyanims.ModContent;
import com.thelostsoul.bodyanims.TacticalMedItem;
import com.thelostsoul.bodyanims.bridge.Bridges;
import com.thelostsoul.bodyanims.net.Payloads;
import com.thelostsoul.bodyanims.server.ActionManager.Bond;
import net.minecraft.server.level.ServerPlayer;
import net.minecraft.world.InteractionHand;
import net.minecraft.world.entity.HumanoidArm;
import net.minecraft.world.item.ItemStack;
import net.minecraft.world.item.UseAnim;
import net.neoforged.neoforge.network.PacketDistributor;

/** Decides which clip belongs to an item. */
public final class Treatments {
    private Treatments() {
    }

    /** FirstAid has just put `stack` on `part` (its own screen has already held the button for the player). */
    public static void applied(ServerPlayer p, ItemStack stack, BodyPart part) {
        MedKind kind = MedKind.of(stack);
        if (kind != null && Config.MEDICINE.get()) {
            MedKind.Clip c = kind.clip(part, Bridges.injuries(p), p.getMainArm() == HumanoidArm.LEFT);
            ActionManager.start(p, c.anim(), c.mirror(), 0, Bond.NONE, part);
        }
    }

    static void useStarted(ServerPlayer p, ItemStack stack, InteractionHand hand, int duration) {
        boolean left = (hand == InteractionHand.MAIN_HAND) == (p.getMainArm() == HumanoidArm.LEFT);
        MedKind kind = MedKind.of(stack);
        if (kind != null) {
            if (Config.MEDICINE.get()) {
                BodyPart part = kind.worstPart(Bridges.injuries(p));
                MedKind.Clip c = stack.getItem() instanceof TacticalMedItem own ? own.clipFor(p, hand) : kind.clip(part, Bridges.injuries(p), left);
                ActionManager.start(p, c.anim(), c.mirror(), duration, Bond.ITEM_USE, part);
            }
        } else if (stack.is(ModContent.IGNORED)) {
            return;
        } else if (stack.is(ModContent.RADIOS)) {
            if (Config.RADIO.get()) {
                ActionManager.start(p, "action_radio_talk", left, 0, Bond.ITEM_USE, null);
            }
        } else if (Config.EAT_DRINK.get()) {
            UseAnim use = stack.getUseAnimation();
            if (use == UseAnim.DRINK || use == UseAnim.EAT && Bridges.isDrink(stack)) {
                ActionManager.start(p, "action_drink_canteen", left, duration, Bond.ITEM_USE, null);
            } else if (use == UseAnim.EAT) {
                ActionManager.start(p, "action_eat_ration", left, duration, Bond.ITEM_USE, null);
            }
        }
    }

    static void impact(ServerPlayer p, AnimDef def, boolean mirror, float strength) {
        PacketDistributor.sendToPlayersTrackingEntityAndSelf(p,
                new Payloads.Impact(p.getId(), def.name(), mirror, strength));
    }
}
