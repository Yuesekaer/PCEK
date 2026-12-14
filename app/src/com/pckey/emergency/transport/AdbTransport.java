package com.pckey.emergency.transport;

import com.pckey.emergency.core.Protocol;

import java.io.BufferedInputStream;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.BlockingQueue;

/**
 * ADB transport: the phone listens on 127.0.0.1 and the PC runs
 *   adb forward tcp:58400 tcp:58400
 * then its receiver connects to localhost. This is the only technically sound
 * way to use ADB from a phone towards a PC; "adb shell input" injects into the
 * phone, not into the computer.
 */
public final class AdbTransport implements Transport {
    private final int port;
    private final String token;
    private volatile String sessionToken;

    private volatile Callback cb;
    private volatile boolean closed;
    private volatile boolean connected;
    private ServerSocket server;
    private Socket client;
    private OutputStream clientOut;
    private Thread thread;
    private final BlockingQueue<byte[]> queue = new ArrayBlockingQueue<>(64);
    private volatile int seq;
    private String remoteVersion;

    public AdbTransport(int port, String token) {
        this.port = port;
        this.token = token == null ? "" : token;
        this.sessionToken = this.token;
    }

    @Override
    public String id() {
        return "adb";
    }

    @Override
    public String label() {
        return "ADB 转发";
    }

    @Override
    public boolean isConnected() {
        return connected;
    }

    @Override
    public void connect(Callback callback) {
        this.cb = callback;
        closed = false;
        thread = new Thread(this::serve, "adb-accept");
        thread.setDaemon(true);
        thread.start();
        startWriter();
    }

    private void serve() {
        try {
            server = new ServerSocket();
            server.setReuseAddress(true);
            server.bind(new InetSocketAddress(InetAddress.getByName("127.0.0.1"), port));
            status(false, "等待 PC：adb forward tcp:" + port + " tcp:" + port);
            while (!closed) {
                Socket s = server.accept();
                s.setTcpNoDelay(true);
                if (!handshake(s)) {
                    closeQuietly(s);
                    continue;
                }
                client = s;
                clientOut = s.getOutputStream();
                queue.clear();
                connected = true;
                status(true, "ADB 已连接（127.0.0.1:" + port + "）");
                readUntilEof(s.getInputStream());
                connected = false;
                clientOut = null;
                if (!closed) status(false, "ADB 连接已断开，等待 PC 重连…");
                closeQuietly(s);
            }
        } catch (Exception e) {
            if (!closed) status(false, "ADB 端口监听失败：" + e.getMessage());
        }
    }

    private boolean handshake(Socket s) {
        try {
            s.setSoTimeout(5000);
            BufferedInputStream in = new BufferedInputStream(s.getInputStream());
            String line = readLine(in, 256);
            if (line == null) return false;
            if (!line.startsWith("EK2 ") && !line.startsWith("EK1 ")) {
                s.getOutputStream().write("ERR proto\n".getBytes(StandardCharsets.UTF_8));
                return false;
            }
            String rest = line.substring(4).trim();
            int split = rest.indexOf(' ');
            remoteVersion = split >= 0 ? rest.substring(0, split) : rest;
            String got = split >= 0 ? rest.substring(split + 1) : "";
            if (line.startsWith("EK1 ")) {
                remoteVersion = "2.0.0";
                got = rest;
            }
            if (!token.isEmpty() && !token.equals(got)) {
                s.getOutputStream().write("ERR token\n".getBytes(StandardCharsets.UTF_8));
                return false;
            }
            // If the phone has no fixed token, adopt the token the PC sent.
            // Otherwise the handshake succeeds but every frame HMAC would be
            // computed with a different key ("HMAC 校验失败").
            sessionToken = token.isEmpty() ? got : token;
            s.getOutputStream().write(("OK 2 " + com.pckey.emergency.core.Protocol.APP_VERSION +
                    " " + sessionToken + "\n").getBytes(StandardCharsets.UTF_8));
            s.getOutputStream().flush();
            s.setSoTimeout(0);
            if (!com.pckey.emergency.core.Protocol.APP_VERSION.equals(remoteVersion) && cb != null) {
                cb.onVersionMismatch(remoteVersion,
                        com.pckey.emergency.core.Protocol.APP_VERSION);
            }
            return true;
        } catch (Exception e) {
            return false;
        }
    }

    private void startWriter() {
        Thread w = new Thread(() -> {
            while (!closed) {
                try {
                    byte[] f = queue.take();
                    OutputStream o = clientOut;
                    if (o != null) {
                        synchronized (this) {
                            o.write(f);
                            o.flush();
                        }
                    }
                } catch (InterruptedException e) {
                    return;
                } catch (Exception e) {
                    // The peer went away; the read loop will reset state.
                }
            }
        }, "adb-writer");
        w.setDaemon(true);
        w.start();
    }

    private void readUntilEof(InputStream in) {
        byte[] buf = new byte[256];
        try {
            while (!closed) {
                int n = in.read(buf);
                if (n < 0) return;
            }
        } catch (Exception ignored) {
        }
    }

    private static String readLine(InputStream in, int max) throws Exception {
        ByteArrayOutputStream b = new ByteArrayOutputStream();
        while (b.size() < max) {
            int c = in.read();
            if (c < 0) return null;
            if (c == '\n') return new String(b.toByteArray(), StandardCharsets.UTF_8);
            b.write(c);
        }
        return null;
    }

    @Override
    public void sendState(int mods, int[] usages) {
        if (!connected) return;
        byte[] f = Protocol.keyFrame(seq++, mods, usages,
                sessionToken.getBytes(StandardCharsets.UTF_8));
        queue.offer(f);
        if (queue.size() > 48) queue.poll();
    }

    @Override
    public void sendReleaseAll() {
        if (!connected) return;
        queue.offer(Protocol.controlFrame(Protocol.TYPE_RELEASE, seq++,
                sessionToken.getBytes(StandardCharsets.UTF_8)));
    }

    @Override
    public void disconnect() {
        closed = true;
        connected = false;
        closeQuietly(client);
        try {
            if (server != null) server.close();
        } catch (Exception ignored) {
        }
        if (thread != null) thread.interrupt();
    }

    private void closeQuietly(Socket s) {
        try {
            if (s != null) s.close();
        } catch (Exception ignored) {
        }
    }

    private void status(boolean c, String m) {
        Callback c2 = cb;
        if (c2 != null) c2.onStatus(c, m);
    }
}
