package com.thelostsoul.bodyanims.net;

import com.thelostsoul.bodyanims.BodyAnims;
import com.thelostsoul.bodyanims.server.ActionManager;
import io.netty.buffer.ByteBuf;
import net.minecraft.network.codec.ByteBufCodecs;
import net.minecraft.network.codec.StreamCodec;
import net.minecraft.network.protocol.common.custom.CustomPacketPayload;
import net.minecraft.server.level.ServerPlayer;
import net.neoforged.neoforge.network.event.RegisterPayloadHandlersEvent;
import net.neoforged.neoforge.network.registration.PayloadRegistrar;

/** The server decides what is played; clients only receive it and may end their own screen-bound loops. */
public final class Payloads {
    /** @param progress animation ticks already elapsed (for players that come into view later) */
    public record Play(int entity, String anim, boolean mirror, float speed, float progress) implements CustomPacketPayload {
        public static final Type<Play> TYPE = new Type<>(BodyAnims.id("play"));
        static final StreamCodec<ByteBuf, Play> CODEC = StreamCodec.composite(ByteBufCodecs.VAR_INT, Play::entity, ByteBufCodecs.STRING_UTF8, Play::anim,
                ByteBufCodecs.BOOL, Play::mirror, ByteBufCodecs.FLOAT, Play::speed, ByteBufCodecs.FLOAT, Play::progress, Play::new);

        @Override
        public Type<Play> type() {
            return TYPE;
        }
    }

    public record Stop(int entity) implements CustomPacketPayload {
        public static final Type<Stop> TYPE = new Type<>(BodyAnims.id("stop"));
        static final StreamCodec<ByteBuf, Stop> CODEC = StreamCodec.composite(ByteBufCodecs.VAR_INT, Stop::entity, Stop::new);

        @Override
        public Type<Stop> type() {
            return TYPE;
        }
    }

    public record Impact(int entity, String anim, boolean mirror, float strength) implements CustomPacketPayload {
        public static final Type<Impact> TYPE = new Type<>(BodyAnims.id("impact"));
        static final StreamCodec<ByteBuf, Impact> CODEC = StreamCodec.composite(ByteBufCodecs.VAR_INT, Impact::entity, ByteBufCodecs.STRING_UTF8, Impact::anim,
                ByteBufCodecs.BOOL, Impact::mirror, ByteBufCodecs.FLOAT, Impact::strength, Impact::new);

        @Override
        public Type<Impact> type() {
            return TYPE;
        }
    }

    public record State(int entity, int flags) implements CustomPacketPayload {
        public static final Type<State> TYPE = new Type<>(BodyAnims.id("state"));
        static final StreamCodec<ByteBuf, State> CODEC = StreamCodec.composite(ByteBufCodecs.VAR_INT, State::entity, ByteBufCodecs.VAR_INT, State::flags, State::new);

        @Override
        public Type<State> type() {
            return TYPE;
        }
    }

    /** C2S: the terminal screen was closed. Carries no data, so there is nothing to forge. */
    public record EndLoop() implements CustomPacketPayload {
        public static final Type<EndLoop> TYPE = new Type<>(BodyAnims.id("end_loop"));
        static final StreamCodec<ByteBuf, EndLoop> CODEC = StreamCodec.unit(new EndLoop());

        @Override
        public Type<EndLoop> type() {
            return TYPE;
        }
    }

    /** Filled in by the client entry point; stays empty on a dedicated server. */
    public interface ClientReceiver {
        void play(Play p);

        void stop(Stop p);

        void impact(Impact p);

        void state(State p);
    }

    public static ClientReceiver client;

    private Payloads() {
    }

    public static void register(RegisterPayloadHandlersEvent e) {
        PayloadRegistrar r = e.registrar("1");
        r.playToClient(Play.TYPE, Play.CODEC, (p, c) -> client.play(p));
        r.playToClient(Stop.TYPE, Stop.CODEC, (p, c) -> client.stop(p));
        r.playToClient(Impact.TYPE, Impact.CODEC, (p, c) -> client.impact(p));
        r.playToClient(State.TYPE, State.CODEC, (p, c) -> client.state(p));
        r.playToServer(EndLoop.TYPE, EndLoop.CODEC, (p, c) -> ActionManager.endScreenLoop((ServerPlayer) c.player()));
    }
}
