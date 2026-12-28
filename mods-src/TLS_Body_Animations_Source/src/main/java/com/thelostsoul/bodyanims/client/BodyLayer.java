package com.thelostsoul.bodyanims.client;

import com.thelostsoul.bodyanims.AnimDef;
import dev.kosmx.playerAnim.api.TransformType;
import dev.kosmx.playerAnim.api.firstPerson.FirstPersonConfiguration;
import dev.kosmx.playerAnim.api.firstPerson.FirstPersonMode;
import dev.kosmx.playerAnim.api.layered.ModifierLayer;
import dev.kosmx.playerAnim.api.layered.modifier.AbstractFadeModifier;
import dev.kosmx.playerAnim.api.layered.modifier.AbstractModifier;
import dev.kosmx.playerAnim.core.util.Ease;
import dev.kosmx.playerAnim.core.util.Vec3f;
import net.minecraft.util.Mth;

/** A PlayerAnimator layer whose influence on each body part can be dialled in and out smoothly. */
final class BodyLayer extends ModifierLayer<Clip> {
    private static final float WEIGHT_STEP = 0.2f;

    /** Weight of a body part: previous tick, now, wanted. */
    private static final class Weight {
        float old = 1f, now = 1f, goal = 1f;

        void tick() {
            old = now;
            now = Mth.approach(now, goal, WEIGHT_STEP);
        }

        void snap() {
            old = now = goal;
        }

        float at(float partial) {
            return Mth.lerp(partial, old, now);
        }
    }

    private final class Mask extends AbstractModifier {
        @Override
        public void tick() {
            for (Weight w : weights) {
                w.tick();
            }
            super.tick();
        }

        @Override
        public Vec3f get3DTransform(String bone, TransformType type, float partial, Vec3f base) {
            Vec3f v = super.get3DTransform(bone, type, partial, base);
            if (firstPersonMode == FirstPersonMode.THIRD_PERSON_MODEL && FirstPersonMode.isFirstPersonPass() && bone.equals("body")) {
                return FirstPerson.lockToCamera(type, v, partial);
            }
            float w = weight(bone, type).at(partial);
            return w >= 1f ? v : base.scale(1f - w).add(v.scale(w));
        }

        @Override
        public FirstPersonMode getFirstPersonMode(float partial) {
            return firstPersonMode;
        }

        @Override
        public FirstPersonConfiguration getFirstPersonConfiguration(float partial) {
            return HANDS;
        }
    }

    private static final FirstPersonConfiguration HANDS = new FirstPersonConfiguration(true, true, true, true);

    final AnimDef.Layer kind;
    FirstPersonMode firstPersonMode = FirstPersonMode.NONE;
    /** Rotation of the arms is separate from their shift: a hand that holds something keeps its pose but follows the shoulder. */
    private final Weight head = new Weight(), torso = new Weight(), rightArm = new Weight(), leftArm = new Weight(), shoulders = new Weight(), lower = new Weight();
    private final Weight[] weights = {head, torso, rightArm, leftArm, shoulders, lower};
    private final Weight full = new Weight();

    BodyLayer(AnimDef.Layer kind) {
        this.kind = kind;
        addModifierLast(new Mask());
    }

    private Weight weight(String bone, TransformType type) {
        return switch (bone) {
            case "head" -> type == TransformType.POSITION ? torso : head;
            case "torso" -> torso;
            case "rightArm" -> type == TransformType.POSITION ? shoulders : rightArm;
            case "leftArm" -> type == TransformType.POSITION ? shoulders : leftArm;
            case "rightLeg", "leftLeg", "body" -> lower;
            default -> full;
        };
    }

    void setMask(float headGoal, float torsoGoal, float rightGoal, float leftGoal, float lowerGoal) {
        head.goal = headGoal;
        torso.goal = shoulders.goal = torsoGoal;
        rightArm.goal = rightGoal;
        leftArm.goal = leftGoal;
        lower.goal = lowerGoal;
        if (!isActive()) {
            for (Weight w : weights) {
                w.snap();
            }
        }
    }

    void crossFade(Clip next, int ticks) {
        // a real item must not shrink in the hand while its place is taken by a prop: swap it at once
        boolean swapsItem = next != null && next.hideItems || getAnimation() != null && getAnimation().hideItems;
        AbstractFadeModifier fade = swapsItem
                ? AbstractFadeModifier.functionalFadeIn(ticks, (bone, type, p) -> type == TransformType.SCALE ? 1f : Ease.INOUTSINE.invoke(p))
                : AbstractFadeModifier.standardFadeIn(ticks, Ease.INOUTSINE);
        replaceAnimationWithFade(fade, next, true);
    }
}
