package com.thelostsoul.bodyanims;

import com.thelostsoul.bodyanims.bridge.Injuries;
import net.minecraft.core.registries.BuiltInRegistries;
import net.minecraft.world.item.ItemStack;

import java.util.EnumSet;
import java.util.Set;

/** What a medical item does to the body, and which animation shows it on a given part. */
public enum MedKind {
    SUTURE(BodyPart.BODY, EnumSet.complementOf(EnumSet.of(BodyPart.HEAD))),
    BANDAGE(BodyPart.LEFT_ARM, EnumSet.allOf(BodyPart.class)),
    TOURNIQUET(BodyPart.LEFT_ARM, EnumSet.of(BodyPart.LEFT_ARM, BodyPart.RIGHT_ARM, BodyPart.LEFT_LEG, BodyPart.RIGHT_LEG)),
    INJECTOR(BodyPart.RIGHT_LEG, EnumSet.noneOf(BodyPart.class)),
    SPLINT(BodyPart.LEFT_LEG, EnumSet.of(BodyPart.LEFT_LEG, BodyPart.RIGHT_LEG, BodyPart.LEFT_ARM, BodyPart.RIGHT_ARM));

    /** `mirror` plays the clip as seen in a mirror: right limb instead of left, tool in the left hand. */
    public record Clip(String anim, boolean mirror) {
    }

    private final BodyPart fallback;
    private final Set<BodyPart> parts;

    MedKind(BodyPart fallback, Set<BodyPart> parts) {
        this.fallback = fallback;
        this.parts = parts;
    }

    /** The most damaged part this kind can treat, or null if nothing needs it. */
    public BodyPart worstPart(Injuries inj) {
        if (inj == null || parts.isEmpty()) {
            return null;
        }
        BodyPart worst = null;
        float ratio = 0.999f;
        for (BodyPart p : parts) {
            if (inj.ratio(p) < ratio) {
                ratio = inj.ratio(p);
                worst = p;
            }
        }
        return worst;
    }

    /** @param part treated part or null to choose by injuries; `leftHanded` only matters for the injector */
    public Clip clip(BodyPart part, Injuries inj, boolean leftHanded) {
        if (this == INJECTOR) {
            boolean legHurt = inj != null && Math.min(inj.ratio(BodyPart.LEFT_LEG), inj.ratio(BodyPart.RIGHT_LEG)) < 0.5f;
            return new Clip(legHurt ? "med_inject_arm" : "med_inject_thigh", leftHanded);
        }
        BodyPart p = part != null ? part : worstPart(inj);
        if (p == null) {
            p = fallback;
        }
        if (p == BodyPart.HEAD) {
            return new Clip("med_bandage_head", false);
        }
        if (p == BodyPart.BODY) {
            return new Clip(this == SUTURE ? "med_suture_torso" : "med_bandage_torso", false);
        }
        boolean right = p.isRight();
        return switch (this) {
            case SUTURE -> p.isArm() ? new Clip(right ? "med_suture_arm_right" : "med_suture_arm_left", false) : new Clip("med_suture_leg", right);
            case BANDAGE -> p.isArm() ? new Clip(right ? "med_bandage_arm_right" : "med_bandage_arm_left", false) : new Clip("med_bandage_leg", right);
            case TOURNIQUET -> new Clip(p.isArm() ? "med_tourniquet_arm" : "med_tourniquet_leg", right);
            default -> new Clip(p.isArm() ? "med_splint_arm" : "med_splint_leg", right);
        };
    }

    /** Tags first (they are the way to bind other mods), then FirstAid's own items by id. */
    public static MedKind of(ItemStack stack) {
        if (stack.isEmpty() || stack.is(ModContent.IGNORED)) {
            return null;
        }
        if (stack.getItem() instanceof TacticalMedItem own) {
            return own.kind;
        }
        if (stack.is(ModContent.SUTURES)) {
            return SUTURE;
        }
        if (stack.is(ModContent.BANDAGES)) {
            return BANDAGE;
        }
        if (stack.is(ModContent.TOURNIQUETS)) {
            return TOURNIQUET;
        }
        if (stack.is(ModContent.INJECTORS)) {
            return INJECTOR;
        }
        if (stack.is(ModContent.SPLINTS)) {
            return SPLINT;
        }
        var id = BuiltInRegistries.ITEM.getKey(stack.getItem());
        if (id.getNamespace().equals("firstaid")) {
            String s = id.getPath();
            if (s.contains("inject")) {
                return INJECTOR;
            }
            if (s.contains("bandage") || s.contains("plaster")) {
                return BANDAGE;
            }
        }
        return null;
    }
}
