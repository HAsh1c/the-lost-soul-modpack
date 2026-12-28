package com.thelostsoul.bodyanims.client;

import com.thelostsoul.bodyanims.AnimDef;
import com.thelostsoul.bodyanims.Config;
import dev.kosmx.playerAnim.api.TransformType;
import dev.kosmx.playerAnim.api.firstPerson.FirstPersonMode;
import dev.kosmx.playerAnim.core.util.Vec3f;
import net.minecraft.client.Camera;
import net.minecraft.client.Minecraft;
import net.minecraft.client.gui.screens.inventory.AbstractContainerScreen;
import net.minecraft.client.player.LocalPlayer;
import net.minecraft.util.Mth;

/**
 * How the local player sees an action through their own eyes.
 * <ul>
 * <li>Clips of a wounded leg, with First-Person Model: its body is shown with animated arms, the view tilts to the leg.</li>
 * <li>Everything else, and always without that mod: PlayerAnimator draws arms and tool, locked to the camera so that
 * they stay exactly where they were choreographed at any view angle.</li>
 * </ul>
 */
final class FirstPerson {
    private static final float PIVOT = 0.7f, EYE = 1.62f;      // PlayerAnimator turns the body around y = 0.7
    private static float choreographedPitch;
    private static boolean bodyMode;
    private static float assist, assistOld, assistPitch;

    private FirstPerson() {
    }

    static boolean isView() {
        Minecraft mc = Minecraft.getInstance();
        return mc.player != null && mc.options.getCameraType().isFirstPerson() && mc.getCameraEntity() == mc.player;
    }

    /** Called every tick; `clip` is null when no action is running. Returns the mode for the action layer. */
    static FirstPersonMode update(Clip clip, boolean fadingOut) {
        Minecraft mc = Minecraft.getInstance();
        assistOld = assist;
        boolean playing = clip != null && clip.firstPerson;
        // settings of First-Person Model must not be saved with our temporary value
        boolean foreignScreen = mc.screen != null && !(mc.screen instanceof AbstractContainerScreen) && !(mc.screen instanceof net.minecraft.client.gui.screens.ChatScreen);
        FirstPersonMode mode = FirstPersonMode.NONE;
        if (Config.FIRST_PERSON.get() && isView() && (playing || fadingOut)) {
            AnimDef def = playing ? clip.def : null;
            if (playing) {
                choreographedPitch = def.camPitch();
                bodyMode = def.fullBody() && !def.loop() && !foreignScreen && FpmBridge.showBodyArms();
            }
            if (!bodyMode) {
                FpmBridge.release();
                FpmBridge.suppress(true);
                mode = FirstPersonMode.THIRD_PERSON_MODEL;
            }
            alignBody(mc.player);
        } else {
            reset();
        }
        boolean tilt = bodyMode && playing && Config.CAMERA_ASSIST.get();
        if (tilt) {
            assistPitch = choreographedPitch;
        }
        assist = Mth.approach(assist, tilt ? 1f : 0f, 0.1f);
        return mode;
    }

    static void reset() {
        bodyMode = false;
        FpmBridge.release();
    }

    private static void alignBody(LocalPlayer p) {
        p.yBodyRot = p.yHeadRot;
        p.yBodyRotO = p.yHeadRotO;
    }

    static float assistedPitch(float pitch, float partial) {
        float k = Mth.lerp(partial, assistOld, assist);
        k = k * k * (3f - 2f * k);
        return k <= 0f ? pitch : Mth.lerp(k, pitch, assistPitch);
    }

    /**
     * Rewrites the "body" transform of the hands-only pass: p' = E + R (A p - e), where A is the shift of the clip, e the
     * eye it was choreographed for, E the real eye and R the difference between the real and the choreographed view.
     */
    static Vec3f lockToCamera(TransformType type, Vec3f clip, float partial) {
        if (type != TransformType.ROTATION && type != TransformType.POSITION) {
            return clip;
        }
        Minecraft mc = Minecraft.getInstance();
        LocalPlayer p = mc.player;
        if (p == null) {
            return clip;
        }
        Camera cam = mc.gameRenderer.getMainCamera();
        float pitch = -(cam.getXRot() - choreographedPitch) * Mth.DEG_TO_RAD;
        float yaw = Mth.wrapDegrees(Mth.rotLerp(partial, p.yBodyRotO, p.yBodyRot) - cam.getYRot()) * Mth.DEG_TO_RAD;
        if (type == TransformType.ROTATION) {
            return new Vec3f(pitch, yaw, 0f);
        }
        double feet = Mth.lerp(partial, p.yo, p.getY()) + (p.isCrouching() ? -0.125 * p.getScale() : 0.0);
        float eye = (float) ((cam.getPosition().y - feet) / p.getScale());
        float x = clip.getX(), y = clip.getY() + PIVOT - EYE, z = clip.getZ();
        float cp = Mth.cos(pitch), sp = Mth.sin(pitch), cy = Mth.cos(yaw), sy = Mth.sin(yaw);
        float y1 = y * cp - z * sp, z1 = y * sp + z * cp;
        return new Vec3f(x * cy + z1 * sy, eye - PIVOT + y1, -x * sy + z1 * cy);
    }
}
