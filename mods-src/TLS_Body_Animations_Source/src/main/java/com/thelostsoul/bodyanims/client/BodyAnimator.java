package com.thelostsoul.bodyanims.client;

import com.thelostsoul.bodyanims.AnimCatalog;
import com.thelostsoul.bodyanims.AnimDef;
import com.thelostsoul.bodyanims.BodyAnims;
import com.thelostsoul.bodyanims.Config;
import com.thelostsoul.bodyanims.ModContent;
import com.thelostsoul.bodyanims.bridge.Bridges;
import com.thelostsoul.bodyanims.net.Payloads;
import com.thelostsoul.bodyanims.server.BodyStates;
import dev.kosmx.playerAnim.minecraftApi.PlayerAnimationAccess;
import net.minecraft.client.Minecraft;
import net.minecraft.client.player.AbstractClientPlayer;
import net.minecraft.sounds.SoundSource;
import net.minecraft.util.Mth;
import net.minecraft.world.InteractionHand;
import net.minecraft.world.entity.HumanoidArm;
import net.neoforged.neoforge.network.PacketDistributor;

import java.util.HashMap;
import java.util.Map;

/** Chooses what every layer of one player shows, once per client tick. */
final class BodyAnimator {
    private static final Map<Integer, BodyAnimator> ALL = new HashMap<>();
    private static final int FADE_OUT = 8;

    private final AbstractClientPlayer player;
    private final BodyLayer state, tremor, action, impact;
    private int flags;
    private String stateName;
    private boolean oneShot;
    private boolean wasSprinting;
    private int sprintTicks, stillTicks, actionAge, fadeOutLeft;
    private String forced;             // debug: a looping state or tremor shown regardless of the condition

    private BodyAnimator(AbstractClientPlayer player) {
        this.player = player;
        var data = PlayerAnimationAccess.getPlayerAssociatedData(player);
        state = (BodyLayer) data.get(BodyAnims.id("state"));
        tremor = (BodyLayer) data.get(BodyAnims.id("tremor"));
        action = (BodyLayer) data.get(BodyAnims.id("action"));
        impact = (BodyLayer) data.get(BodyAnims.id("impact"));
    }

    static BodyAnimator of(AbstractClientPlayer p) {
        BodyAnimator a = ALL.get(p.getId());
        if (a == null || a.player != p) {
            ALL.put(p.getId(), a = new BodyAnimator(p));
        }
        return a;
    }

    static BodyAnimator peek(AbstractClientPlayer p) {
        BodyAnimator a = ALL.get(p.getId());
        return a != null && a.player == p ? a : null;
    }

    static void tickAll(Minecraft mc) {
        for (AbstractClientPlayer p : mc.level.players()) {
            of(p).tick();
        }
        ALL.values().removeIf(a -> a.player.isRemoved());
    }

    static void clear() {
        ALL.clear();
    }

    Clip actionClip() {
        return action.getAnimation();
    }

    void setFlags(int flags) {
        this.flags = flags;
    }

    // ------------------------------------------------------------------ orders from the server or the debug command
    void playAction(String name, boolean mirror, float speed, float progress, boolean local) {
        AnimDef def = AnimCatalog.get(name);
        Clip c = def == null ? null : Clip.create(def, mirror, speed, 1f, progress, isView());
        if (c == null) {
            return;
        }
        c.local = local;
        action.crossFade(c, def.fullBody() ? 7 : 5);
        actionAge = 0;
        fadeOutLeft = 0;
    }

    void stopAction() {
        if (action.getAnimation() != null) {
            action.crossFade(null, 6);
            fadeOutLeft = 6;
        }
    }

    void playImpact(String name, boolean mirror, float strength, boolean local) {
        AnimDef def = AnimCatalog.get(name);
        if (def == null || !Config.IMPACT_LAYER.get() || (flags & BodyStates.DOWN) != 0) {
            return;
        }
        Clip c = Clip.create(def, mirror, 1f, strength, 0f, false);
        if (c != null) {
            c.local = local;
            impact.crossFade(c, 2);
        }
    }

    void debug(AnimDef def) {
        switch (def.layer()) {
            case ACTION -> playAction(def.name(), false, 1f, 0f, true);
            case IMPACT -> playImpact(def.name(), false, 1f, true);
            default -> {
                forced = def.name();
                if (def.layer() == AnimDef.Layer.STATE) {
                    setState(forced);
                }
            }
        }
    }

    void debugStop() {
        forced = null;
        stopAction();
    }

    // ------------------------------------------------------------------ every tick
    private boolean isView() {
        return player == Minecraft.getInstance().player && FirstPerson.isView();
    }

    private void tick() {
        boolean view = isView();
        boolean down = (flags & BodyStates.DOWN) != 0 || !player.isAlive() || player.isSleeping();
        boolean parkour = Bridges.parkour(player) || Bridges.parkourAnimating(player);
        boolean gun = Bridges.holdsGun(player);
        boolean gunBusy = gun && Bridges.gunBusy(player);
        tickAction(view, down);
        tickState(view, down || parkour || player.isPassenger() || player.isFallFlying() || player.isVisuallySwimming() || player.isInWater() && !player.onGround()
                || player.onClimbable() || player.getAbilities().flying || player.isAutoSpinAttack() || player.isSpectator() || Bridges.loadingMagazine(player), gun, gunBusy);
        tickTremor(view, down || parkour, gun);
        tickImpact(view, down, gun);
    }

    private void tickAction(boolean view, boolean down) {
        Clip c = action.getAnimation();
        if (c != null) {
            actionAge++;
            c.setFirstPerson(view);
            playLocalCues(c);
            if (down || !c.isActive() || !c.def.loop() && c.tickIndex() >= c.def.ticks() - 3) {
                action.crossFade(null, FADE_OUT);
                fadeOutLeft = FADE_OUT;
                c = null;
            }
        }
        if (player != Minecraft.getInstance().player) {
            return;
        }
        // the device screen is known to this client only
        if (c != null && !c.local && c.def.name().equals("action_terminal_use") && actionAge > 15 && Minecraft.getInstance().screen == null) {
            PacketDistributor.sendToServer(new Payloads.EndLoop());
            stopAction();
            c = null;
        }
        action.firstPersonMode = FirstPerson.update(c, c == null && fadeOutLeft > 0);
        if (fadeOutLeft > 0) {
            fadeOutLeft--;
        }
    }

    private void tickState(boolean view, boolean suppressed, boolean gun, boolean gunBusy) {
        double dx = player.getX() - player.xo, dz = player.getZ() - player.zo;
        float speed = (float) Math.sqrt(dx * dx + dz * dz);
        boolean moving = speed > 0.015f;
        stillTicks = moving ? 0 : stillTicks + 1;
        moving |= stillTicks < 3;                       // remote players arrive in steps
        Clip act = action.getAnimation();
        boolean fullBodyAction = act != null && act.def.fullBody();

        String want = null;
        if (!suppressed && !fullBodyAction) {
            want = forced != null && AnimCatalog.get(forced).layer() == AnimDef.Layer.STATE ? forced : choose(moving, speed, gunBusy);
        }
        Clip c = state.getAnimation();
        if (oneShot && (c == null || !c.isActive() || c.tickIndex() >= c.def.ticks() - 1)) {
            oneShot = false;
            stateName = null;
            if (want == null && c != null) {
                state.crossFade(null, 4);
            }
        }
        boolean keepOneShot = oneShot && !suppressed && !fullBodyAction && want == null;
        if (!keepOneShot && (want == null ? stateName != null : !want.equals(stateName))) {
            setState(want);
        }
        c = state.getAnimation();
        if (c != null && c.def.refSpeed() > 0) {
            c.speed = Mth.lerp(0.3f, c.speed, Mth.clamp(speed / c.def.refSpeed(), 0.55f, 1.7f));       // feet follow the ground
        }

        boolean handsBusy = act != null || player.isUsingItem() || player.swinging || gunBusy;
        float upper = view || gunBusy || act != null ? 0f : 1f;
        boolean additiveArms = c != null && c.def.additive().contains("rightArm") && !gun;
        float right = handsBusy ? 0f : additiveArms || free(HumanoidArm.RIGHT) ? upper : 0f;
        float left = handsBusy ? 0f : additiveArms || free(HumanoidArm.LEFT) && !gun ? upper : 0f;
        state.setMask(upper, upper, right, left, 1f);
    }

    /** Null = nothing of ours, the vanilla (or other mod's) pose stays. */
    private String choose(boolean moving, float speed, boolean gunBusy) {
        boolean limpLeft = (flags & BodyStates.LIMP_LEFT) != 0, limpRight = (flags & BodyStates.LIMP_RIGHT) != 0;
        boolean torso = (flags & BodyStates.TORSO) != 0, exhausted = (flags & BodyStates.EXHAUSTED) != 0, shock = (flags & BodyStates.SHOCK) != 0;
        boolean sprinting = player.isSprinting();
        boolean sprintStarted = sprinting && !wasSprinting, sprintEnded = !sprinting && wasSprinting && sprintTicks > 12;
        sprintTicks = sprinting ? sprintTicks + 1 : 0;
        wasSprinting = sprinting;
        if (!player.onGround() && !limpLeft && !limpRight) {
            return null;
        }
        if (player.isCrouching()) {
            return !Config.CROUCH.get() || gunBusy ? null : moving ? "move_tactical_crouch_walk" : "move_tactical_crouch_idle";
        }
        if (Config.MOVEMENT_LAYER.get()) {
            if (moving) {
                if (limpLeft || limpRight) {
                    return limpLeft && limpRight ? "move_limp_both" : limpLeft ? "move_limp_left" : "move_limp_right";
                }
                if (torso) {
                    return "move_wounded_torso";
                }
                if (exhausted && speed > 0.14f) {
                    return "move_exhausted_run";
                }
            } else if (shock) {
                return "state_shock_collapse";
            } else if (torso) {
                return "idle_wounded_torso";
            } else if (exhausted) {
                return "move_exhausted_idle";
            }
        }
        if (Config.SPRINT_TRANSITIONS.get() && !gunBusy && (sprintStarted || sprintEnded) && forced == null) {
            setState(sprintStarted ? "move_sprint_start" : "move_sprint_stop");
            oneShot = state.getAnimation() != null;
        }
        return null;
    }

    private void setState(String name) {
        AnimDef def = name == null ? null : AnimCatalog.get(name);
        // the clips press the left hand to the side; if only the right one is free, use the mirrored clip
        boolean mirror = def != null && name.contains("wounded_torso") && !free(HumanoidArm.LEFT) && free(HumanoidArm.RIGHT);
        Clip c = def == null ? null : Clip.create(def, mirror, 1f, 1f, 0f, false);
        state.crossFade(c, def == null ? 6 : def.loop() ? 7 : 4);
        stateName = name;
        oneShot = def != null && !def.loop();
    }

    private void tickTremor(boolean view, boolean off, boolean gun) {
        boolean want = !off && Config.MOVEMENT_LAYER.get() && ((flags & BodyStates.TREMOR) != 0 || "state_pain_tremor".equals(forced));
        if (want && tremor.getAnimation() == null) {
            Clip c = Clip.create(AnimCatalog.get("state_pain_tremor"), false, 1f, 1f, 0f, false);
            if (c != null) {
                tremor.crossFade(c, 8);
            }
        } else if (!want && tremor.getAnimation() != null) {
            tremor.crossFade(null, 8);
        }
        float w = view ? 0f : gun ? 0.4f : 1f;
        tremor.setMask(w, w, w, w, w);
    }

    private void tickImpact(boolean view, boolean down, boolean gun) {
        Clip c = impact.getAnimation();
        if (c != null) {
            playLocalCues(c);
            if (down || !c.isActive() || c.tickIndex() >= c.def.ticks() - 1) {
                impact.crossFade(null, 4);
            }
        }
        float upper = view ? 0f : 1f;
        float arms = gun ? 0.35f : 1f;                  // both hands stay on the weapon
        impact.setMask(upper, upper, upper * arms, upper * arms, 1f);
    }

    private boolean free(HumanoidArm arm) {
        return player.getItemInHand(arm == player.getMainArm() ? InteractionHand.MAIN_HAND : InteractionHand.OFF_HAND).isEmpty();
    }

    private void playLocalCues(Clip c) {
        for (AnimDef.Cue q = c.local ? c.nextCue() : null; q != null; q = c.nextCue()) {
            player.level().playLocalSound(player.getX(), player.getY() + 1.0, player.getZ(), ModContent.sound(q.sound()), SoundSource.PLAYERS, q.volume(), q.pitch(), false);
        }
    }
}
