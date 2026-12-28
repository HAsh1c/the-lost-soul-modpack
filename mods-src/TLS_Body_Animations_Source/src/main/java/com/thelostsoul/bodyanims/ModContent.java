package com.thelostsoul.bodyanims;

import com.mojang.serialization.MapCodec;
import net.minecraft.core.registries.Registries;
import net.minecraft.sounds.SoundEvent;
import net.minecraft.tags.ItemTags;
import net.minecraft.tags.TagKey;
import net.minecraft.world.item.CreativeModeTabs;
import net.minecraft.world.item.Item;
import net.neoforged.bus.api.IEventBus;
import net.neoforged.neoforge.common.conditions.ICondition;
import net.neoforged.neoforge.event.BuildCreativeModeTabContentsEvent;
import net.neoforged.neoforge.registries.DeferredHolder;
import net.neoforged.neoforge.registries.DeferredItem;
import net.neoforged.neoforge.registries.DeferredRegister;
import net.neoforged.neoforge.registries.NeoForgeRegistries;

import java.util.LinkedHashMap;
import java.util.Map;

public final class ModContent {
    private static final DeferredRegister.Items ITEMS = DeferredRegister.createItems(BodyAnims.MOD_ID);
    private static final DeferredRegister<SoundEvent> SOUNDS = DeferredRegister.create(Registries.SOUND_EVENT, BodyAnims.MOD_ID);
    private static final DeferredRegister<MapCodec<? extends ICondition>> CONDITIONS =
            DeferredRegister.create(NeoForgeRegistries.Keys.CONDITION_CODECS, BodyAnims.MOD_ID);

    /** Item id = prop name used by the animation manifest. */
    public static final Map<String, DeferredItem<TacticalMedItem>> PROPS = new LinkedHashMap<>();
    private static final Map<String, DeferredHolder<SoundEvent, SoundEvent>> SOUND_BY_NAME = new LinkedHashMap<>();

    public static final TagKey<Item> SUTURES = tag("animates_as/suture");
    public static final TagKey<Item> BANDAGES = tag("animates_as/bandage");
    public static final TagKey<Item> TOURNIQUETS = tag("animates_as/tourniquet");
    public static final TagKey<Item> INJECTORS = tag("animates_as/injector");
    public static final TagKey<Item> SPLINTS = tag("animates_as/splint");
    public static final TagKey<Item> RADIOS = tag("animates_as/radio");
    public static final TagKey<Item> TERMINALS = tag("animates_as/terminal");
    public static final TagKey<Item> IGNORED = tag("animates_as/nothing");

    static {
        item("suture_kit", MedKind.SUTURE, new Item.Properties().durability(4));
        item("tactical_bandage", MedKind.BANDAGE, new Item.Properties().stacksTo(16));
        item("tourniquet", MedKind.TOURNIQUET, new Item.Properties().stacksTo(8));
        item("autoinjector", MedKind.INJECTOR, new Item.Properties().stacksTo(8));
        item("medical_splint", MedKind.SPLINT, new Item.Properties().stacksTo(8));
        AnimCatalog.all().values().stream().flatMap(d -> d.sounds().stream()).map(AnimDef.Cue::sound).distinct().sorted()
                .forEach(n -> SOUND_BY_NAME.put(n, SOUNDS.register(n, id -> SoundEvent.createFixedRangeEvent(id, 12f))));
        CONDITIONS.register("items_enabled", () -> ItemsEnabledCondition.CODEC);
    }

    private ModContent() {
    }

    private static void item(String name, MedKind kind, Item.Properties p) {
        PROPS.put(name, ITEMS.register(name, () -> new TacticalMedItem(kind, p)));
    }

    private static TagKey<Item> tag(String path) {
        return ItemTags.create(BodyAnims.id(path));
    }

    public static SoundEvent sound(String name) {
        return SOUND_BY_NAME.get(name).get();
    }

    static void register(IEventBus bus) {
        ITEMS.register(bus);
        SOUNDS.register(bus);
        CONDITIONS.register(bus);
        bus.addListener((BuildCreativeModeTabContentsEvent e) -> {
            if (e.getTabKey() == CreativeModeTabs.TOOLS_AND_UTILITIES && Config.ITEMS_ENABLED.get()) {
                PROPS.values().forEach(e::accept);
            }
        });
    }
}
