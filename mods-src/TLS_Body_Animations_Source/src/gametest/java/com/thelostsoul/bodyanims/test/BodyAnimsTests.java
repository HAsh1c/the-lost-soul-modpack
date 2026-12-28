package com.thelostsoul.bodyanims.test;

import com.mojang.authlib.GameProfile;
import com.thelostsoul.bodyanims.AnimCatalog;
import com.thelostsoul.bodyanims.ModContent;
import com.thelostsoul.bodyanims.bridge.Bridges;
import com.thelostsoul.bodyanims.server.ActionManager;
import com.thelostsoul.bodyanims.server.BodyStates;
import ichttt.mods.firstaid.api.damagesystem.AbstractPlayerDamageModel;
import ichttt.mods.firstaid.api.healing.ItemHealing;
import ichttt.mods.firstaid.common.util.CommonUtils;
import net.minecraft.core.registries.BuiltInRegistries;
import net.minecraft.gametest.framework.GameTest;
import net.minecraft.gametest.framework.GameTestHelper;
import net.minecraft.resources.ResourceLocation;
import net.minecraft.server.level.ServerPlayer;
import net.minecraft.world.InteractionHand;
import net.minecraft.world.entity.ai.attributes.Attributes;
import net.minecraft.world.item.ItemStack;
import net.minecraft.world.item.Items;
import net.neoforged.fml.common.Mod;
import net.neoforged.neoforge.common.NeoForge;
import net.neoforged.neoforge.common.util.FakePlayer;
import net.neoforged.neoforge.event.tick.PlayerTickEvent;
import net.neoforged.neoforge.gametest.GameTestHolder;
import net.neoforged.neoforge.gametest.PrefixGameTestTemplate;

import java.util.UUID;
import java.util.function.Consumer;

@Mod("tls_body_animations_test")
@GameTestHolder("tls_body_animations_test")
@PrefixGameTestTemplate(false)
public final class BodyAnimsTests {
    private static final String EMPTY = "empty";

    private static ServerPlayer player(GameTestHelper h) {
        UUID id = UUID.randomUUID();
        ServerPlayer p = new FakePlayer(h.getLevel(), new GameProfile(id, "t" + id.toString().substring(0, 8)));
        p.setPos(h.absoluteVec(new net.minecraft.world.phys.Vec3(1.5, 2, 1.5)));
        p.setOnGround(true);
        return p;
    }

    private static void tick(ServerPlayer p) {
        p.tickCount++;
        p.setOnGround(true);
        NeoForge.EVENT_BUS.post(new PlayerTickEvent.Post(p));
    }

    private static void hurt(ServerPlayer p, Consumer<AbstractPlayerDamageModel> change) {
        change.accept(CommonUtils.getDamageModel(p));
    }

    private static void expect(GameTestHelper h, ServerPlayer p, String anim) {
        String now = ActionManager.current(p);
        h.assertTrue(java.util.Objects.equals(anim, now), "expected " + anim + ", got " + now);
    }

    @GameTest(template = EMPTY)
    public static void content(GameTestHelper h) {
        h.assertTrue(AnimCatalog.all().size() == 40, "catalog size " + AnimCatalog.all().size());
        AnimCatalog.all().values().forEach(d -> d.sounds().forEach(c -> h.assertTrue(ModContent.sound(c.sound()) != null, c.sound())));
        for (String i : ModContent.PROPS.keySet()) {
            h.assertTrue(h.getLevel().getRecipeManager().byKey(ResourceLocation.fromNamespaceAndPath("tls_body_animations", i)).isPresent(), "no recipe " + i);
        }
        ItemStack fa = new ItemStack(BuiltInRegistries.ITEM.get(ResourceLocation.parse("firstaid:bandage")));
        h.assertTrue(fa.is(ModContent.BANDAGES), "firstaid:bandage is not in the tag");
        h.succeed();
    }

    @GameTest(template = EMPTY)
    public static void bridges(GameTestHelper h) {
        ServerPlayer p = player(h);
        CommonUtils.getDamageModel(p);          // a real player gets the model on joining the world
        Bridges.thirst(p);
        Bridges.isDrink(new ItemStack(Items.POTION));
        Bridges.holdsGun(p);
        Bridges.gunBusy(p);
        Bridges.parkour(p);
        String alive = Bridges.alive();
        h.assertTrue(alive.equals("firstaid thirst tacz parcool"), "alive: " + alive);
        h.assertTrue(Bridges.injuries(p) != null, "no damage model");
        h.succeed();
    }

    /** Own item: right part, slowdown, healing, one use of durability, clean finish. */
    @GameTest(template = EMPTY, timeoutTicks = 200)
    public static void ownItem(GameTestHelper h) {
        ServerPlayer p = player(h);
        hurt(p, m -> m.RIGHT_ARM.currentHealth = 0.5f);
        ItemStack kit = new ItemStack(ModContent.PROPS.get("suture_kit").get());
        p.setItemInHand(InteractionHand.MAIN_HAND, kit);
        kit.use(h.getLevel(), p, InteractionHand.MAIN_HAND);
        expect(h, p, "med_suture_arm_right");
        h.assertTrue(p.isUsingItem(), "not using");
        h.assertTrue(kit.getUseDuration(p) == 114, "duration " + kit.getUseDuration(p));
        float before = CommonUtils.getDamageModel(p).RIGHT_ARM.currentHealth;
        h.onEachTick(() -> tick(p));
        h.runAfterDelay(20, () -> {
            expect(h, p, "med_suture_arm_right");
            ItemStack out = kit.finishUsingItem(h.getLevel(), p);
            h.assertTrue(out.getDamageValue() == 1, "durability " + out.getDamageValue());
            h.assertTrue(CommonUtils.getDamageModel(p).RIGHT_ARM.currentHealth > before, "not healed");
            p.stopUsingItem();
            tick(p);
            expect(h, p, null);
            h.succeed();
        });
    }

    /** FirstAid sets a healer on a part: the matching clip starts, slows the player and ends by itself. */
    @GameTest(template = EMPTY, timeoutTicks = 200)
    public static void firstAidHealer(GameTestHelper h) {
        ServerPlayer p = player(h);
        double speed = p.getAttributeValue(Attributes.MOVEMENT_SPEED);
        hurt(p, m -> m.LEFT_LEG.currentHealth = 1f);
        tick(p);
        ItemStack s = new ItemStack(BuiltInRegistries.ITEM.get(ResourceLocation.parse("firstaid:bandage")));
        CommonUtils.getDamageModel(p).LEFT_LEG.activeHealer = ((ItemHealing) s.getItem()).createNewHealer(s);
        tick(p);
        expect(h, p, "med_bandage_leg");
        h.assertTrue(p.getAttributeValue(Attributes.MOVEMENT_SPEED) < speed * 0.2, "no slowdown");
        h.onEachTick(() -> tick(p));
        h.runAfterDelay(110, () -> {
            expect(h, p, null);
            h.assertTrue(Math.abs(p.getAttributeValue(Attributes.MOVEMENT_SPEED) - speed) < 1.0E-6, "slowdown is stuck");
            h.succeed();
        });
    }

    @GameTest(template = EMPTY)
    public static void states(GameTestHelper h) {
        ServerPlayer p = player(h);
        hurt(p, m -> {
            m.RIGHT_LEG.currentHealth = 0.5f;
            m.BODY.currentHealth = 1f;
        });
        for (int i = 0; i < 10; i++) {
            tick(p);
        }
        int f = BodyStates.flags(p);
        h.assertTrue((f & BodyStates.LIMP_RIGHT) != 0 && (f & BodyStates.LIMP_LEFT) == 0 && (f & BodyStates.TORSO) != 0, "flags " + f);
        h.succeed();
    }

    /** Eating is tied to the use of the item and is interrupted with it. */
    @GameTest(template = EMPTY)
    public static void eating(GameTestHelper h) {
        ServerPlayer p = player(h);
        p.getFoodData().setFoodLevel(5);
        p.setItemInHand(InteractionHand.MAIN_HAND, new ItemStack(Items.BREAD));
        p.getMainHandItem().use(h.getLevel(), p, InteractionHand.MAIN_HAND);
        expect(h, p, "action_eat_ration");
        tick(p);
        expect(h, p, "action_eat_ration");
        p.releaseUsingItem();
        expect(h, p, null);
        h.succeed();
    }

    /** A real blow goes through FirstAid's damage event and interrupts the treatment. */
    @GameTest(template = EMPTY)
    public static void hitInterrupts(GameTestHelper h) {
        ServerPlayer p = player(h);
        p.setInvulnerable(false);
        h.assertTrue(ActionManager.start(p, "med_suture_torso", false, 0, ActionManager.Bond.NONE, null), "did not start");
        var zombie = h.spawn(net.minecraft.world.entity.EntityType.ZOMBIE, 2, 2, 2);
        var before = CommonUtils.getDamageModel(p);
        var event = new ichttt.mods.firstaid.api.event.FirstAidLivingDamageEvent(p, damaged(p), before, h.getLevel().damageSources().mobAttack(zombie), 0f);
        NeoForge.EVENT_BUS.post(event);
        expect(h, p, null);
        zombie.discard();
        h.succeed();
    }

    private static AbstractPlayerDamageModel damaged(ServerPlayer p) {
        AbstractPlayerDamageModel m = CommonUtils.getDamageModel(player2(p));
        m.BODY.currentHealth -= 3f;
        return m;
    }

    private static ServerPlayer player2(ServerPlayer p) {
        return new FakePlayer(p.serverLevel(), new GameProfile(UUID.randomUUID(), "copy"));
    }
}