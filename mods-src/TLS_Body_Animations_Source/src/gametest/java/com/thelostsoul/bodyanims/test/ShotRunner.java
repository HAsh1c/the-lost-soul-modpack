package com.thelostsoul.bodyanims.test;

import net.minecraft.client.CameraType;
import net.minecraft.client.Minecraft;
import net.minecraft.client.Screenshot;
import net.minecraft.client.gui.screens.TitleScreen;
import net.minecraft.core.registries.Registries;
import net.minecraft.world.Difficulty;
import net.minecraft.world.level.GameRules;
import net.minecraft.world.level.GameType;
import net.minecraft.world.level.LevelSettings;
import net.minecraft.world.level.WorldDataConfiguration;
import net.minecraft.world.level.levelgen.WorldOptions;
import net.minecraft.world.level.levelgen.presets.WorldPresets;
import net.neoforged.api.distmarker.Dist;
import net.neoforged.fml.common.Mod;
import net.neoforged.neoforge.client.ClientCommandHandler;
import net.neoforged.neoforge.client.event.ClientTickEvent;
import net.neoforged.neoforge.common.NeoForge;

import java.util.ArrayList;
import java.util.List;

/** Client half of the checks: name:view:pitch:tick[/tick...], view = 1 (first person), 3 (behind), f (front). */
@Mod(value = "tls_body_animations_test", dist = Dist.CLIENT)
public final class ShotRunner {
    private final List<String[]> shots = new ArrayList<>();
    private boolean created;
    private int wait = 100, age = -1, index = 0;

    public ShotRunner() {
        for (String s : System.getProperty("tls.shots", "").split(",")) {
            if (!s.isBlank()) {
                shots.add(s.split(":"));
            }
        }
        if (!shots.isEmpty()) {
            NeoForge.EVENT_BUS.addListener((ClientTickEvent.Post e) -> tick(Minecraft.getInstance()));
        }
    }

    private void tick(Minecraft mc) {
        if (!created) {
            if (mc.screen instanceof TitleScreen && mc.getOverlay() == null) {
                created = true;
                // The test window never has focus: the pause screen would drop every held key.
                mc.options.pauseOnLostFocus = false;
                GameRules rules = new GameRules();
                rules.getRule(GameRules.RULE_DAYLIGHT).set(false, null);
                rules.getRule(GameRules.RULE_DOMOBSPAWNING).set(false, null);
                mc.createWorldOpenFlows().createFreshLevel("shots" + System.currentTimeMillis(),
                        new LevelSettings("shots", GameType.SURVIVAL, false, Difficulty.EASY, true, rules, WorldDataConfiguration.DEFAULT),
                        new WorldOptions(1L, false, false),
                        r -> r.registryOrThrow(Registries.WORLD_PRESET).getHolderOrThrow(WorldPresets.FLAT).value().createWorldDimensions(), mc.screen);
            }
            return;
        }
        // FirstAid shows its rules once per world; closing it any other way than by its button brings it back.
        if (mc.screen != null && mc.screen.getClass().getSimpleName().equals("KnockdownNoticeScreen")) {
            for (var child : List.copyOf(mc.screen.children())) {
                if (child instanceof net.minecraft.client.gui.components.Button button && button.active) {
                    button.onPress();
                    break;
                }
            }
            return;
        }
        if (mc.player == null || mc.level == null || wait-- > 0) {
            return;
        }
        if (index >= shots.size()) {
            System.out.println("SHOTS DONE " + index);
            mc.stop();
            return;
        }
        String[] s = shots.get(index);
        boolean inventory = s[0].equals("!inventory"), use = s[0].startsWith("!use_");
        if (mc.screen != null && !inventory) {
            mc.setScreen(null);
        }
        mc.options.hideGui = true;
        mc.options.setCameraType(s[1].equals("1") ? CameraType.FIRST_PERSON : s[1].equals("3") ? CameraType.THIRD_PERSON_BACK : CameraType.THIRD_PERSON_FRONT);
        mc.player.setXRot(Float.parseFloat(s[2]));
        if (inventory && age > 3 && !(mc.screen instanceof net.minecraft.client.gui.screens.inventory.InventoryScreen)) {
            mc.setScreen(new net.minecraft.client.gui.screens.inventory.InventoryScreen(mc.player));
        }
        String[] ticks = s[3].split("/");
        if (++age == 0) {
            if (inventory) {
                for (String i : com.thelostsoul.bodyanims.ModContent.PROPS.keySet()) {
                    mc.player.connection.sendCommand("give @s tls_body_animations:" + i);
                }
                mc.setScreen(new net.minecraft.client.gui.screens.inventory.InventoryScreen(mc.player));
            } else if (use) {
                mc.player.connection.sendCommand("clear @s");
                mc.player.connection.sendCommand("give @s tls_body_animations:" + s[0].substring(5));
                mc.player.connection.sendCommand("damage @s 2 minecraft:generic");
                mc.player.getInventory().selected = 0;
            } else {
                ClientCommandHandler.runCommand("tlsanim play " + s[0]);
            }
        }
        if (use && age >= 20) {
            mc.options.keyUse.setDown(true);
        }
        for (String t : ticks) {
            if (age == Integer.parseInt(t)) {
                if (use) {
                    System.out.println("USE " + s[0] + " t" + age + " using=" + mc.player.isUsingItem() + " " + com.thelostsoul.bodyanims.bridge.Bridges.injuries(mc.player));
                }
                Screenshot.grab(mc.gameDirectory, String.format("%02d_%s_%s_t%s.png", index, s[0].replace("!", ""), s[1], t), mc.getMainRenderTarget(), c -> { });
            }
        }
        if (age >= Integer.parseInt(ticks[ticks.length - 1])) {
            mc.options.keyUse.setDown(false);
            mc.setScreen(null);
            ClientCommandHandler.runCommand("tlsanim stop");
            age = -1;
            wait = 12;
            index++;
        }
    }
}