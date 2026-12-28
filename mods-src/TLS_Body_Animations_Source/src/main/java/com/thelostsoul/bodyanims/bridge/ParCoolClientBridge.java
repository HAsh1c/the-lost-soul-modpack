package com.thelostsoul.bodyanims.bridge;

import com.alrex.parcool.client.animation.system.PlayerAnimator;
import net.minecraft.client.player.AbstractClientPlayer;
import net.minecraft.world.entity.player.Player;

final class ParCoolClientBridge {
    private ParCoolClientBridge() {
    }

    static boolean animating(Player p) {
        PlayerAnimator a = p instanceof AbstractClientPlayer c ? PlayerAnimator.get(c) : null;
        return a != null && !a.isIdle();
    }
}