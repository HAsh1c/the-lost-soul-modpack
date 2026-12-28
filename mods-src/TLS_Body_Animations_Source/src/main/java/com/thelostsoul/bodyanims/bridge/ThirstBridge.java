package com.thelostsoul.bodyanims.bridge;

import dev.ghen.thirst.api.ThirstHelper;
import dev.ghen.thirst.foundation.common.capability.ModAttachment;
import net.minecraft.world.entity.player.Player;
import net.minecraft.world.item.ItemStack;

final class ThirstBridge {
    private ThirstBridge() {
    }

    static int level(Player p) {
        return p.getData(ModAttachment.PLAYER_THIRST.get()).getThirst();
    }

    static boolean isDrink(ItemStack s) {
        return ThirstHelper.isDrink(s);
    }
}