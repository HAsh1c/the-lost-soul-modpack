package com.thelostsoul.bodyanims;

import com.mojang.serialization.MapCodec;
import net.neoforged.neoforge.common.conditions.ICondition;

/** Drops the recipes of the medical items when they are switched off in the config. */
public final class ItemsEnabledCondition implements ICondition {
    public static final ItemsEnabledCondition INSTANCE = new ItemsEnabledCondition();
    public static final MapCodec<ItemsEnabledCondition> CODEC = MapCodec.unit(INSTANCE);

    @Override
    public boolean test(IContext context) {
        return Config.ITEMS_ENABLED.get();
    }

    @Override
    public MapCodec<? extends ICondition> codec() {
        return CODEC;
    }
}
