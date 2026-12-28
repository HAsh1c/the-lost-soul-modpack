package com.thelostsoul.bodyanims;

import com.thelostsoul.bodyanims.bridge.Bridges;
import com.thelostsoul.bodyanims.bridge.Injuries;
import com.thelostsoul.bodyanims.server.ActionManager;
import net.minecraft.ChatFormatting;
import net.minecraft.network.chat.Component;
import net.minecraft.server.level.ServerPlayer;
import net.minecraft.world.InteractionHand;
import net.minecraft.world.InteractionResultHolder;
import net.minecraft.world.effect.MobEffectInstance;
import net.minecraft.world.effect.MobEffects;
import net.minecraft.world.entity.HumanoidArm;
import net.minecraft.world.entity.LivingEntity;
import net.minecraft.world.entity.player.Player;
import net.minecraft.world.item.Item;
import net.minecraft.world.item.ItemStack;
import net.minecraft.world.item.TooltipFlag;
import net.minecraft.world.item.UseAnim;
import net.minecraft.world.level.Level;

import java.util.List;

/** Held use lasts exactly as long as the animation; releasing the button interrupts both. */
public final class TacticalMedItem extends Item {
    public final MedKind kind;

    public TacticalMedItem(MedKind kind, Properties properties) {
        super(properties);
        this.kind = kind;
    }

    @Override
    public InteractionResultHolder<ItemStack> use(Level level, Player player, InteractionHand hand) {
        ItemStack stack = player.getItemInHand(hand);
        boolean on = Config.ITEMS_ENABLED.get();
        if (!on || !needed(player)) {
            if (level.isClientSide) {
                player.displayClientMessage(Component.translatable("message.tls_body_animations." + (on ? "no_wound" : "items_disabled")), true);
            }
            return InteractionResultHolder.fail(stack);
        }
        player.startUsingItem(hand);
        return InteractionResultHolder.consume(stack);
    }

    private boolean needed(Player player) {
        if (kind == MedKind.INJECTOR || player.isCreative()) {
            return true;
        }
        Injuries inj = Bridges.injuries(player);
        return inj != null ? kind.worstPart(inj) != null : player.getHealth() < player.getMaxHealth();
    }

    @Override
    public int getUseDuration(ItemStack stack, LivingEntity entity) {
        Injuries inj = entity instanceof Player p ? Bridges.injuries(p) : null;
        return AnimCatalog.get(kind.clip(null, inj, false).anim()).ticks();
    }

    @Override
    public UseAnim getUseAnimation(ItemStack stack) {
        return UseAnim.NONE;
    }

    public MedKind.Clip clipFor(Player player, InteractionHand hand) {
        boolean left = (hand == InteractionHand.MAIN_HAND) == (player.getMainArm() == HumanoidArm.LEFT);
        return kind.clip(null, Bridges.injuries(player), left);
    }

    @Override
    public ItemStack finishUsingItem(ItemStack stack, Level level, LivingEntity entity) {
        if (!(entity instanceof ServerPlayer player)) {
            return stack;
        }
        // the part was fixed when the treatment began; a new wound must not redirect it
        BodyPart part = ActionManager.takeTreatedPart(player);
        if (kind == MedKind.INJECTOR) {
            if (!Bridges.relievePain(player)) {
                player.addEffect(new MobEffectInstance(MobEffects.REGENERATION, 200, 0));
            }
        } else {
            double amount = switch (kind) {
                case SUTURE -> Config.HEAL_SUTURE.get();
                case TOURNIQUET -> Config.HEAL_TOURNIQUET.get();
                case SPLINT -> Config.HEAL_SPLINT.get();
                default -> Config.HEAL_BANDAGE.get();
            };
            if (part == null || !Bridges.healPart(player, part, (float) amount)) {
                player.heal((float) amount);
            }
        }
        if (stack.isDamageableItem()) {
            stack.hurtAndBreak(1, player, LivingEntity.getSlotForHand(player.getUsedItemHand()));
        } else {
            stack.consume(1, player);
        }
        return stack;
    }

    @Override
    public void appendHoverText(ItemStack stack, TooltipContext context, List<Component> lines, TooltipFlag flag) {
        lines.add(Component.translatable(getDescriptionId() + ".desc").withStyle(ChatFormatting.GRAY));
    }
}
