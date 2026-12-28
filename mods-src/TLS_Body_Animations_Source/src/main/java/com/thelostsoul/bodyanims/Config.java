package com.thelostsoul.bodyanims;

import net.neoforged.neoforge.common.ModConfigSpec;
import net.neoforged.neoforge.common.ModConfigSpec.BooleanValue;
import net.neoforged.neoforge.common.ModConfigSpec.DoubleValue;
import net.neoforged.neoforge.common.ModConfigSpec.IntValue;

public final class Config {
    private Config() {
    }

    // ---- common: triggers and balance, decided by the server
    public static final BooleanValue MEDICINE, EAT_DRINK, RADIO, TERMINAL, LOOT, PICKUP, HITS, HARD_LANDING, STATES, SOUNDS;
    public static final BooleanValue ITEMS_ENABLED, SLOWDOWN;
    public static final DoubleValue INTERRUPT_DAMAGE, LIMP_THRESHOLD, TORSO_THRESHOLD, HARD_LANDING_HEIGHT;
    public static final IntValue TREMOR_PAIN, LOW_FOOD, LOW_THIRST, SPRINT_TICKS;
    public static final DoubleValue HEAL_SUTURE, HEAL_BANDAGE, HEAL_TOURNIQUET, HEAL_SPLINT;
    public static final ModConfigSpec COMMON_SPEC;

    // ---- client: presentation
    public static final BooleanValue FIRST_PERSON, CAMERA_ASSIST, MOVEMENT_LAYER, CROUCH, SPRINT_TRANSITIONS, IMPACT_LAYER;
    public static final ModConfigSpec CLIENT_SPEC;

    static {
        ModConfigSpec.Builder b = new ModConfigSpec.Builder();
        b.push("triggers");
        MEDICINE = b.comment("Treatment animations (FirstAid and own medical items)").define("medicine", true);
        EAT_DRINK = b.comment("Eating and drinking. Turn off if another mod animates food in the hands").define("eatAndDrink", true);
        RADIO = b.define("radio", true);
        TERMINAL = b.define("terminal", true);
        LOOT = b.comment("Searching a chest, crate or corpse container").define("lootContainer", true);
        PICKUP = b.define("pickup", true);
        HITS = b.define("hitReactions", true);
        HARD_LANDING = b.define("hardLanding", true);
        STATES = b.comment("Limping, wounded torso, exhaustion, tremor, shock").define("bodyStates", true);
        SOUNDS = b.define("sounds", true);
        b.pop().push("behaviour");
        SLOWDOWN = b.comment("Slow the player down while treating wounds").define("slowdown", true);
        INTERRUPT_DAMAGE = b.comment("A hit of at least this much damage interrupts an action").defineInRange("interruptDamage", 1.0, 0.0, 1000.0);
        LIMP_THRESHOLD = b.comment("Leg health (0..1) below which the player limps").defineInRange("limpBelow", 0.5, 0.0, 1.0);
        TORSO_THRESHOLD = b.comment("Torso health (0..1) below which the player holds the side").defineInRange("woundedTorsoBelow", 0.45, 0.0, 1.0);
        TREMOR_PAIN = b.comment("FirstAid pain level (1..5) that starts the tremor").defineInRange("tremorPainLevel", 3, 1, 5);
        LOW_FOOD = b.defineInRange("exhaustedFood", 6, 0, 20);
        LOW_THIRST = b.defineInRange("exhaustedThirst", 6, 0, 20);
        SPRINT_TICKS = b.comment("Ticks of continuous sprinting that wear the player out").defineInRange("exhaustedSprintTicks", 500, 20, 72000);
        HARD_LANDING_HEIGHT = b.defineInRange("hardLandingHeight", 3.5, 0.0, 256.0);
        b.pop().push("items");
        ITEMS_ENABLED = b.comment("Suture kit, tactical bandage, tourniquet, autoinjector and splint: usable, craftable, in the creative tab")
                .worldRestart().define("enabled", true);
        HEAL_SUTURE = b.defineInRange("healSuture", 4.0, 0.0, 100.0);
        HEAL_BANDAGE = b.defineInRange("healBandage", 2.5, 0.0, 100.0);
        HEAL_TOURNIQUET = b.defineInRange("healTourniquet", 1.5, 0.0, 100.0);
        HEAL_SPLINT = b.defineInRange("healSplint", 3.0, 0.0, 100.0);
        b.pop();
        COMMON_SPEC = b.build();

        ModConfigSpec.Builder c = new ModConfigSpec.Builder();
        FIRST_PERSON = c.comment("Show the animated hands in first person").define("firstPersonHands", true);
        CAMERA_ASSIST = c.comment("With First-Person Model: tilt the view towards a wounded leg while it is treated").define("cameraAssist", true);
        MOVEMENT_LAYER = c.comment("Limp, wounds and exhaustion").define("movementLayer", true);
        CROUCH = c.comment("Tactical crouch pose").define("tacticalCrouch", true);
        SPRINT_TRANSITIONS = c.define("sprintTransitions", true);
        IMPACT_LAYER = c.comment("Hit reactions, hard landing, picking items up").define("impactLayer", true);
        CLIENT_SPEC = c.build();
    }
}
