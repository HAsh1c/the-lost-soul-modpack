package com.thelostsoul.bodyanims.bridge;

import com.thelostsoul.bodyanims.BodyPart;
import com.thelostsoul.bodyanims.server.HitReactions;
import com.thelostsoul.bodyanims.server.Treatments;
import ichttt.mods.firstaid.api.damagesystem.AbstractDamageablePart;
import ichttt.mods.firstaid.api.damagesystem.AbstractPartHealer;
import ichttt.mods.firstaid.api.damagesystem.AbstractPlayerDamageModel;
import ichttt.mods.firstaid.api.enums.EnumPlayerPart;
import ichttt.mods.firstaid.api.event.FirstAidLivingDamageEvent;
import ichttt.mods.firstaid.common.util.CommonUtils;
import net.minecraft.server.level.ServerPlayer;
import net.minecraft.world.entity.player.Player;
import net.neoforged.bus.api.EventPriority;
import net.neoforged.neoforge.common.NeoForge;

import java.util.HashMap;
import java.util.Map;
import java.util.UUID;

final class FirstAidBridge {
    private static final Map<UUID, AbstractPartHealer[]> HEALERS = new HashMap<>();

    private FirstAidBridge() {
    }

    static void registerEvents() {
        NeoForge.EVENT_BUS.addListener(EventPriority.LOWEST, FirstAidBridge::onDamage);
    }

    static Injuries read(Player p) {
        AbstractPlayerDamageModel m = CommonUtils.getExistingDamageModel(p);
        if (m == null) {
            return null;
        }
        return new Injuries(CommonUtils.getVisibleHealthRatio(m.HEAD), CommonUtils.getVisibleHealthRatio(m.BODY),
                CommonUtils.getVisibleHealthRatio(m.LEFT_ARM), CommonUtils.getVisibleHealthRatio(m.RIGHT_ARM),
                Math.min(CommonUtils.getVisibleHealthRatio(m.LEFT_LEG), CommonUtils.getVisibleHealthRatio(m.LEFT_FOOT)),
                Math.min(CommonUtils.getVisibleHealthRatio(m.RIGHT_LEG), CommonUtils.getVisibleHealthRatio(m.RIGHT_FOOT)),
                m.getPainLevel(), m.isCriticalConditionActive(), m.getUnconsciousTicks() > 0);
    }

    private static BodyPart convert(EnumPlayerPart p) {
        return switch (p) {
            case HEAD -> BodyPart.HEAD;
            case BODY -> BodyPart.BODY;
            case LEFT_ARM -> BodyPart.LEFT_ARM;
            case RIGHT_ARM -> BodyPart.RIGHT_ARM;
            case LEFT_LEG, LEFT_FOOT -> BodyPart.LEFT_LEG;
            case RIGHT_LEG, RIGHT_FOOT -> BodyPart.RIGHT_LEG;
        };
    }

    static void pollHealers(ServerPlayer p) {
        AbstractPlayerDamageModel m = CommonUtils.getExistingDamageModel(p);
        if (m == null) {
            return;
        }
        AbstractPartHealer[] known = HEALERS.get(p.getUUID());
        boolean first = known == null;             // healers restored from the save are not new
        if (first) {
            HEALERS.put(p.getUUID(), known = new AbstractPartHealer[EnumPlayerPart.VALUES.length]);
        }
        for (AbstractDamageablePart part : m) {
            int i = part.part.ordinal();
            AbstractPartHealer now = part.activeHealer;
            if (now != known[i]) {
                known[i] = now;
                if (now != null && !first) {
                    Treatments.applied(p, now.stack, convert(part.part));
                }
            }
        }
    }

    static void forget(ServerPlayer p) {
        HEALERS.remove(p.getUUID());
    }

    static boolean heal(ServerPlayer p, BodyPart part, float amount) {
        AbstractPlayerDamageModel m = CommonUtils.getExistingDamageModel(p);
        if (m == null) {
            return false;
        }
        AbstractDamageablePart target = switch (part) {
            case HEAD -> m.HEAD;
            case BODY -> m.BODY;
            case LEFT_ARM -> m.LEFT_ARM;
            case RIGHT_ARM -> m.RIGHT_ARM;
            case LEFT_LEG -> worse(m.LEFT_LEG, m.LEFT_FOOT);
            case RIGHT_LEG -> worse(m.RIGHT_LEG, m.RIGHT_FOOT);
        };
        target.heal(amount, p, true);
        m.scheduleResync();
        CommonUtils.syncDamageModel(p);
        return true;
    }

    private static AbstractDamageablePart worse(AbstractDamageablePart a, AbstractDamageablePart b) {
        return CommonUtils.getVisibleHealthRatio(a) <= CommonUtils.getVisibleHealthRatio(b) ? a : b;
    }

    static boolean relievePain(ServerPlayer p) {
        AbstractPlayerDamageModel m = CommonUtils.getExistingDamageModel(p);
        if (m == null) {
            return false;
        }
        m.applyMorphine(p);
        m.scheduleResync();
        CommonUtils.syncDamageModel(p);
        return true;
    }

    private static void onDamage(FirstAidLivingDamageEvent e) {
        if (e.isCanceled() || !(e.getEntity() instanceof ServerPlayer p)) {
            return;
        }
        EnumPlayerPart worst = null;
        float most = 0, total = 0;
        for (EnumPlayerPart part : EnumPlayerPart.VALUES) {
            float lost = e.getBeforeDamage().getFromEnum(part).currentHealth - e.getAfterDamage().getFromEnum(part).currentHealth;
            if (lost > 0) {
                total += lost;
                if (lost > most) {
                    most = lost;
                    worst = part;
                }
            }
        }
        if (worst != null) {
            HitReactions.hit(p, e.getSource(), total, convert(worst));
        }
    }
}
