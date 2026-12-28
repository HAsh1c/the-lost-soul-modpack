package com.thelostsoul.bodyanims.bridge;

import com.tacz.guns.api.entity.IGunOperator;
import com.tacz.guns.api.item.IGun;
import net.minecraft.world.entity.LivingEntity;

final class TaczBridge {
    private TaczBridge() {
    }

    static boolean holdsGun(LivingEntity e) {
        return IGun.mainHandHoldGun(e);
    }

    static boolean busy(LivingEntity e) {
        if (!IGun.mainHandHoldGun(e)) {
            return false;
        }
        IGunOperator op = IGunOperator.fromLivingEntity(e);
        return op.getSynIsAiming() || op.getSynShootCoolDown() > 0 || op.getSynReloadState().getStateType().isReloading();
    }
}