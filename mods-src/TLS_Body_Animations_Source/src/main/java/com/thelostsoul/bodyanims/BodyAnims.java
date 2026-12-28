package com.thelostsoul.bodyanims;

import com.mojang.logging.LogUtils;
import com.thelostsoul.bodyanims.bridge.Bridges;
import com.thelostsoul.bodyanims.net.Payloads;
import com.thelostsoul.bodyanims.server.ServerEvents;
import net.minecraft.resources.ResourceLocation;
import net.neoforged.bus.api.IEventBus;
import net.neoforged.fml.ModContainer;
import net.neoforged.fml.common.Mod;
import net.neoforged.fml.config.ModConfig;
import net.neoforged.neoforge.common.NeoForge;
import org.slf4j.Logger;

@Mod(BodyAnims.MOD_ID)
public final class BodyAnims {
    public static final String MOD_ID = "tls_body_animations";
    public static final Logger LOG = LogUtils.getLogger();

    public BodyAnims(IEventBus modBus, ModContainer container) {
        ModContent.register(modBus);
        modBus.addListener(Payloads::register);
        container.registerConfig(ModConfig.Type.COMMON, Config.COMMON_SPEC);
        container.registerConfig(ModConfig.Type.CLIENT, Config.CLIENT_SPEC);
        NeoForge.EVENT_BUS.register(ServerEvents.class);
        Bridges.init();
        LOG.info("{} animations in the catalog", AnimCatalog.all().size());
    }

    public static ResourceLocation id(String path) {
        return ResourceLocation.fromNamespaceAndPath(MOD_ID, path);
    }
}
