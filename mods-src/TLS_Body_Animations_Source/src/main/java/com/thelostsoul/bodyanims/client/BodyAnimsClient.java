package com.thelostsoul.bodyanims.client;

import com.mojang.brigadier.arguments.StringArgumentType;
import com.thelostsoul.bodyanims.AnimCatalog;
import com.thelostsoul.bodyanims.AnimDef;
import com.thelostsoul.bodyanims.BodyAnims;
import com.thelostsoul.bodyanims.net.Payloads;
import dev.kosmx.playerAnim.minecraftApi.PlayerAnimationFactory;
import net.minecraft.ChatFormatting;
import net.minecraft.client.Minecraft;
import net.minecraft.client.player.AbstractClientPlayer;
import net.minecraft.client.renderer.entity.player.PlayerRenderer;
import net.minecraft.client.resources.PlayerSkin;
import net.minecraft.commands.CommandSourceStack;
import net.minecraft.commands.Commands;
import net.minecraft.commands.SharedSuggestionProvider;
import net.minecraft.network.chat.Component;
import net.neoforged.api.distmarker.Dist;
import net.neoforged.bus.api.EventPriority;
import net.neoforged.bus.api.IEventBus;
import net.neoforged.fml.ModContainer;
import net.neoforged.fml.common.Mod;
import net.neoforged.fml.event.lifecycle.FMLClientSetupEvent;
import net.neoforged.neoforge.client.event.ClientPlayerNetworkEvent;
import net.neoforged.neoforge.client.event.ClientTickEvent;
import net.neoforged.neoforge.client.event.EntityRenderersEvent;
import net.neoforged.neoforge.client.event.RegisterClientCommandsEvent;
import net.neoforged.neoforge.client.event.ViewportEvent;
import net.neoforged.neoforge.client.gui.ConfigurationScreen;
import net.neoforged.neoforge.client.gui.IConfigScreenFactory;
import net.neoforged.neoforge.common.NeoForge;

import java.util.stream.Collectors;

@Mod(value = BodyAnims.MOD_ID, dist = Dist.CLIENT)
public final class BodyAnimsClient {
    public BodyAnimsClient(IEventBus modBus, ModContainer container) {
        container.registerExtensionPoint(IConfigScreenFactory.class, ConfigurationScreen::new);
        Payloads.client = new Receiver();
        modBus.addListener((FMLClientSetupEvent e) -> e.enqueueWork(BodyAnimsClient::setup));
        modBus.addListener(BodyAnimsClient::addLayers);
        NeoForge.EVENT_BUS.addListener((ClientTickEvent.Post e) -> tick());
        NeoForge.EVENT_BUS.addListener((ClientPlayerNetworkEvent.LoggingOut e) -> {
            BodyAnimator.clear();
            FirstPerson.reset();
        });
        NeoForge.EVENT_BUS.addListener(EventPriority.LOW, (ViewportEvent.ComputeCameraAngles e) ->
                e.setPitch(FirstPerson.assistedPitch(e.getPitch(), (float) e.getPartialTick())));
        NeoForge.EVENT_BUS.addListener(BodyAnimsClient::commands);
    }

    private static void setup() {
        for (AnimDef.Layer l : AnimDef.Layer.values()) {
            // called from the constructor of the player: nothing but the layer itself may be touched here
            PlayerAnimationFactory.ANIMATION_DATA_FACTORY.registerFactory(BodyAnims.id(l.name().toLowerCase(java.util.Locale.ROOT)), l.priority, p -> new BodyLayer(l));
        }
        FpmBridge.init();
    }

    private static void addLayers(EntityRenderersEvent.AddLayers e) {
        for (PlayerSkin.Model model : e.getSkins()) {
            if (e.getSkin(model) instanceof PlayerRenderer r) {
                r.addLayer(new PropLayer(r, e.getContext().getItemInHandRenderer()));
            }
        }
    }

    private static void tick() {
        Minecraft mc = Minecraft.getInstance();
        if (mc.level != null && mc.player != null && !mc.isPaused()) {
            BodyAnimator.tickAll(mc);
        }
    }

    private static final class Receiver implements Payloads.ClientReceiver {
        private static BodyAnimator find(int entity) {
            Minecraft mc = Minecraft.getInstance();
            return mc.level != null && mc.level.getEntity(entity) instanceof AbstractClientPlayer p ? BodyAnimator.of(p) : null;
        }

        @Override
        public void play(Payloads.Play p) {
            BodyAnimator a = find(p.entity());
            if (a != null) {
                a.playAction(p.anim(), p.mirror(), p.speed(), p.progress(), false);
            }
        }

        @Override
        public void stop(Payloads.Stop p) {
            BodyAnimator a = find(p.entity());
            if (a != null) {
                a.stopAction();
            }
        }

        @Override
        public void impact(Payloads.Impact p) {
            BodyAnimator a = find(p.entity());
            if (a != null) {
                a.playImpact(p.anim(), p.mirror(), p.strength(), false);
            }
        }

        @Override
        public void state(Payloads.State p) {
            BodyAnimator a = find(p.entity());
            if (a != null) {
                a.setFlags(p.flags());
            }
        }
    }

    // ------------------------------------------------------------------ /tlsanim, debugging only
    private static void commands(RegisterClientCommandsEvent e) {
        e.getDispatcher().register(Commands.literal("tlsanim")
                .then(Commands.literal("play").then(Commands.argument("name", StringArgumentType.word())
                        .suggests((c, b) -> SharedSuggestionProvider.suggest(AnimCatalog.all().keySet(), b))
                        .executes(c -> play(c.getSource(), StringArgumentType.getString(c, "name")))))
                .then(Commands.literal("stop").executes(c -> {
                    BodyAnimator.of(Minecraft.getInstance().player).debugStop();
                    return 1;
                }))
                .then(Commands.literal("list").executes(c -> list(c.getSource()))));
    }

    private static int play(CommandSourceStack source, String name) {
        AnimDef def = AnimCatalog.get(name);
        if (def == null) {
            source.sendFailure(Component.translatable("commands.tls_body_animations.unknown", name));
            return 0;
        }
        BodyAnimator.of(Minecraft.getInstance().player).debug(def);
        source.sendSuccess(() -> Component.translatable("commands.tls_body_animations.playing", name, def.ticks()), false);
        return 1;
    }

    private static int list(CommandSourceStack source) {
        for (AnimDef.Layer l : AnimDef.Layer.values()) {
            String names = AnimCatalog.all().values().stream().filter(d -> d.layer() == l).map(AnimDef::name).collect(Collectors.joining(", "));
            source.sendSuccess(() -> Component.literal(l.name() + " (" + l.priority + "): ").withStyle(ChatFormatting.GRAY)
                    .append(Component.literal(names).withStyle(ChatFormatting.WHITE)), false);
        }
        return AnimCatalog.all().size();
    }
}
