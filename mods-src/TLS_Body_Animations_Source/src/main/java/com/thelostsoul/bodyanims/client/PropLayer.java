package com.thelostsoul.bodyanims.client;

import com.mojang.blaze3d.vertex.PoseStack;
import com.mojang.math.Axis;
import com.thelostsoul.bodyanims.AnimDef;
import com.thelostsoul.bodyanims.ModContent;
import dev.kosmx.playerAnim.api.TransformType;
import dev.kosmx.playerAnim.core.util.Vec3f;
import dev.kosmx.playerAnim.impl.IAnimatedPlayer;
import net.minecraft.client.model.PlayerModel;
import net.minecraft.client.player.AbstractClientPlayer;
import net.minecraft.client.renderer.ItemInHandRenderer;
import net.minecraft.client.renderer.MultiBufferSource;
import net.minecraft.client.renderer.entity.RenderLayerParent;
import net.minecraft.client.renderer.entity.layers.PlayerItemInHandLayer;
import net.minecraft.world.entity.HumanoidArm;
import net.minecraft.world.item.ItemDisplayContext;
import net.minecraft.world.item.ItemStack;

import java.util.HashMap;
import java.util.Map;

/**
 * Draws the tool of the running action. It extends PlayerItemInHandLayer because that is the only kind of layer
 * PlayerAnimator keeps in its first-person pass.
 */
final class PropLayer extends PlayerItemInHandLayer<AbstractClientPlayer, PlayerModel<AbstractClientPlayer>> {
    private static final Map<String, ItemStack> STACKS = new HashMap<>();
    private final ItemInHandRenderer itemRenderer;

    PropLayer(RenderLayerParent<AbstractClientPlayer, PlayerModel<AbstractClientPlayer>> parent, ItemInHandRenderer itemRenderer) {
        super(parent, itemRenderer);
        this.itemRenderer = itemRenderer;
    }

    /** The terminal clip taps with the main hand, so the real device is shown in the other one. */
    static boolean movesHeldItem(AnimDef def) {
        return def.name().equals("action_terminal_use");
    }

    @Override
    public void render(PoseStack pose, MultiBufferSource buffers, int light, AbstractClientPlayer player, float limbSwing, float limbSwingAmount,
                       float partialTick, float age, float headYaw, float headPitch) {
        BodyAnimator a = BodyAnimator.peek(player);
        Clip clip = a == null ? null : a.actionClip();
        if (clip == null || !clip.isActive() || player.isInvisible()) {
            return;
        }
        ItemStack right = stack(clip.def.propRight()), left = stack(clip.def.propLeft());
        if (movesHeldItem(clip.def)) {
            left = player.getMainHandItem();
        }
        draw(pose, buffers, light, player, clip.mirror ? left : right, HumanoidArm.RIGHT);
        draw(pose, buffers, light, player, clip.mirror ? right : left, HumanoidArm.LEFT);
    }

    private static ItemStack stack(String prop) {
        return prop == null ? ItemStack.EMPTY : STACKS.computeIfAbsent(prop, k -> new ItemStack(ModContent.PROPS.get(k).get()));
    }

    private void draw(PoseStack pose, MultiBufferSource buffers, int light, AbstractClientPlayer player, ItemStack stack, HumanoidArm arm) {
        if (stack.isEmpty()) {
            return;
        }
        boolean left = arm == HumanoidArm.LEFT;
        String bone = left ? "leftItem" : "rightItem";
        var anim = ((IAnimatedPlayer) player).playerAnimator_getAnimation();
        Vec3f rot = anim.get3DTransform(bone, TransformType.ROTATION, Vec3f.ZERO);
        Vec3f pos = anim.get3DTransform(bone, TransformType.POSITION, Vec3f.ZERO);
        pose.pushPose();
        getParentModel().translateToHand(arm, pose);
        pose.mulPose(Axis.XP.rotationDegrees(-90f));
        pose.mulPose(Axis.YP.rotationDegrees(180f));
        pose.translate((left ? -1f : 1f) / 16f, 0.125f, -0.625f);
        pose.translate(pos.getX() / 16f, pos.getY() / 16f, pos.getZ() / 16f);
        pose.mulPose(Axis.ZP.rotation(rot.getZ()));
        pose.mulPose(Axis.YP.rotation(rot.getY()));
        pose.mulPose(Axis.XP.rotation(rot.getX()));
        itemRenderer.renderItem(player, stack, left ? ItemDisplayContext.THIRD_PERSON_LEFT_HAND : ItemDisplayContext.THIRD_PERSON_RIGHT_HAND,
                left, pose, buffers, light);
        pose.popPose();
    }
}
