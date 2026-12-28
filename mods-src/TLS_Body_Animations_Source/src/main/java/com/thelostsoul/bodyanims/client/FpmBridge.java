package com.thelostsoul.bodyanims.client;

import com.thelostsoul.bodyanims.BodyAnims;
import dev.tr7zw.firstperson.FirstPersonModelCore;
import dev.tr7zw.firstperson.api.ActivationHandler;
import dev.tr7zw.firstperson.api.FirstPersonAPI;
import dev.tr7zw.firstperson.versionless.config.VanillaHands;
import net.neoforged.fml.ModList;

/** First-Person Model. The nested class is loaded only when the mod is there. */
final class FpmBridge {
    private static boolean on;

    private FpmBridge() {
    }

    static void init() {
        on = ModList.get().isLoaded("firstperson");
        guard(Impl::init);
    }

    private static boolean guard(java.util.function.BooleanSupplier body) {
        if (!on) {
            return false;
        }
        try {
            return body.getAsBoolean();
        } catch (LinkageError | RuntimeException e) {
            on = false;
            BodyAnims.LOG.warn("Integration with First-Person Model is off", e);
            return false;
        }
    }

    /** Lets First-Person Model draw the arms of the whole body. False if it is off or insists on vanilla hands. */
    static boolean showBodyArms() {
        return guard(Impl::showBodyArms);
    }

    /** Hides its body for as long as PlayerAnimator draws the hands. */
    static void suppress(boolean value) {
        guard(() -> Impl.suppressed = value);
    }

    static void release() {
        guard(Impl::release);
    }

    private static final class Impl {
        static boolean suppressed;
        private static VanillaHands saved;

        static boolean init() {
            ActivationHandler handler = () -> suppressed;
            FirstPersonAPI.registerPlayerHandler(handler);
            return true;
        }

        static boolean showBodyArms() {
            FirstPersonModelCore core = FirstPersonModelCore.instance;
            suppressed = false;
            if (!core.getLogicHandler().shouldApplyThirdPerson(false)) {
                return false;
            }
            if (saved == null) {
                saved = core.getConfig().vanillaHandsMode;
                core.getConfig().vanillaHandsMode = VanillaHands.OFF;
            }
            if (core.getLogicHandler().showVanillaHands()) {       // an item from its "always vanilla" list, e.g. a gun
                release();
                return false;
            }
            return true;
        }

        static boolean release() {
            suppressed = false;
            if (saved != null) {
                FirstPersonModelCore.instance.getConfig().vanillaHandsMode = saved;
                saved = null;
            }
            return true;
        }
    }
}
