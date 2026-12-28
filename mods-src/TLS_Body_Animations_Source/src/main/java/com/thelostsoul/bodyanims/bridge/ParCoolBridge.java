package com.thelostsoul.bodyanims.bridge;

import com.alrex.parcool.api.action.Action;
import com.alrex.parcool.api.action.ContinuableAction;
import com.alrex.parcool.common.Parkourability;
import com.alrex.parcool.common.action.impl.ChargeJump;
import com.alrex.parcool.common.action.impl.FastRun;
import com.alrex.parcool.common.action.impl.SuperSprint;
import net.minecraft.world.entity.player.Player;

final class ParCoolBridge {
    private ParCoolBridge() {
    }

    static boolean busy(Player p) {
        Parkourability k = Parkourability.get(p);
        if (k == null) {
            return false;
        }
        for (Action a : k.getActions()) {
            // plain running and the sneak-charge are ordinary movement, not parkour
            if (a instanceof ContinuableAction c && c.isDoing() && !(a instanceof FastRun || a instanceof SuperSprint || a instanceof ChargeJump)) {
                return true;
            }
        }
        return false;
    }
}