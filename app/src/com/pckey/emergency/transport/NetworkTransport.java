package com.pckey.emergency.transport;

import com.pckey.emergency.core.Protocol;

import java.io.BufferedInputStream;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.BlockingQueue;

/** LAN transport to the Windows receiver (TCP + HMAC token) with auto-reconnect. */
public final class NetworkTransport implements Transport {
    private static final int MAX_RETRIES = 5;

    private final String host;
    private final int port;
    private final String token;
    private volatile String activeToken;

    private volatile Callback cb;
    private volatile boolean connected;
    private volatile boolean manualClose;
    private volatile long lastIn;
    private volatile int generation;
    private volatile int failedGeneration;
    private int attempt;

    private Socket socket;
    private OutputStream out;
    private final BlockingQueue<byte[]> queue = new ArrayBlockingQueue<>(64);
    private int seq;
    private String remoteVersion;

    public NetworkTransport(String host, int port, String token) {
        this.host = host;
        this.port = port;
        this.token = token == null ? "" : token;
        this.activeToken = this.token;
    }

    @Override
    public String id() {
        return "net";
    }

    @Override
    public String label() {
        return "网络";
    }

    @Override
    public boolean isConnected() {
        return connected;
    }

    @Override
    public void connect(Callback callback) {
        this.cb = callback;
        this.manualClose = false;
        this.attempt = 0;
        startAttempt();
    }

    private void startAttempt() {
        final int g = ++generation;
        queue.clear();
        Thread t = new Thread(() -> run(g), "net-connect");
        t.setDaemon(true);
        t.start();
    }

    private void run(int g) {
        if (g != generation || manualClose) return;
        try {
            Socket s = new Socket();
            s.connect(new InetSocketAddress(host, port), 5000);
            s.setTcpNoDelay(true);
            s.setSoTimeout(6000);
            if (g != generation || manualClose) {
                s.close();
                return;
            }
            socket = s;
            out = s.getOutputStream();
            out.write(Protocol.handshake(token));
            out.flush();
            InputStream in = new BufferedInputStream(s.getInputStream());
            String ack = readLine(in, 128);
            if (ack == null) {
                throw new java.io.IOException("接收器无响应：请确认电脑 IP、端口、防火墙，以及手机令牌是否与接收器一致");
            }
            if (!ack.startsWith("OK")) {
                if (ack.contains("ERR token")) {
                    throw new java.io.IOException("配对令牌不一致：请把手机令牌改成接收器窗口显示的 6 位令牌，或清空手机令牌");
                }
                throw new java.io.IOException(ack.trim());
            }
            // The receiver may return its effective token: "OK 1 123456".
            // An empty phone token adopts the receiver token instead of failing
            // every subsequent HMAC frame.
            String[] ackParts = ack.trim().split("\\s+");
            if (ack.startsWith("OK 2 ")) {
                if (ackParts.length >= 4) {
                    remoteVersion = ackParts[2];
                    activeToken = ackParts[3];
                } else if (ackParts.length == 3) {
                    remoteVersion = ackParts[2];
                    activeToken = token;
                } else {
                    activeToken = token;
                }
            } else {
                // Older receiver: "OK 1 <token>".
                remoteVersion = "2.0.0";
                activeToken = ackParts.length >= 3 ? ackParts[2] : token;
            }
            if (remoteVersion != null && !remoteVersion.equals(Protocol.APP_VERSION) && cb != null) {
                cb.onVersionMismatch(remoteVersion, Protocol.APP_VERSION);
            }
            connected = true;
            lastIn = System.currentTimeMillis();
            status(true, "已连接 " + host + ":" + port);
            startWriter(g);
            startHeartbeat(g);
            readLoop(g, in);
        } catch (Exception e) {
            fail(g, "连接失败：" + e.getMessage());
        }
    }

    private void startWriter(int g) {
        Thread w = new Thread(() -> {
            while (g == generation && !manualClose) {
                try {
                    byte[] f = queue.take();
                    synchronized (this) {
                        if (out != null) {
                            out.write(f);
                            out.flush();
                        }
                    }
                } catch (InterruptedException e) {
                    return;
                } catch (Exception e) {
                    fail(g, "发送失败：" + e.getMessage());
                    return;
                }
            }
        }, "net-writer");
        w.setDaemon(true);
        w.start();
    }

    private void startHeartbeat(int g) {
        Thread h = new Thread(() -> {
            while (g == generation && !manualClose && connected) {
                try {
                    Thread.sleep(2000);
                } catch (InterruptedException e) {
                    return;
                }
                if (g != generation || !connected) return;
                if (System.currentTimeMillis() - lastIn > 8000) {
                    fail(g, "心跳超时");
                    return;
                }
                queue.offer(Protocol.controlFrame(Protocol.TYPE_PING, seq++,
                        activeToken.getBytes(StandardCharsets.UTF_8)));
            }
        }, "net-heartbeat");
        h.setDaemon(true);
        h.start();
    }

    private void readLoop(int g, InputStream in) {
        byte[] buf = new byte[256];
        try {
            while (g == generation && !manualClose) {
                int n = in.read(buf);
                if (n < 0) break;
                lastIn = System.currentTimeMillis();
            }
            if (g == generation && !manualClose) fail(g, "PC 端关闭了连接");
        } catch (Exception e) {
            if (g == generation && !manualClose) fail(g, "连接中断：" + e.getMessage());
        }
    }

    @Override
    public void sendState(int mods, int[] usages) {
        if (!connected) return;
        offer(Protocol.keyFrame(seq++, mods, usages, activeToken.getBytes(StandardCharsets.UTF_8)));
    }

    @Override
    public void sendReleaseAll() {
        if (!connected) return;
        offer(Protocol.controlFrame(Protocol.TYPE_RELEASE, seq++,
                activeToken.getBytes(StandardCharsets.UTF_8)));
    }

    private void offer(byte[] frame) {
        if (!queue.offer(frame)) {
            queue.poll();
            queue.offer(frame);
        }
    }

    private void fail(int g, String message) {
        if (g != generation || manualClose || failedGeneration == g) return;
        failedGeneration = g;
        connected = false;
        try {
            if (socket != null) socket.close();
        } catch (Exception ignored) {
        }
        socket = null;
        out = null;
        if (attempt < MAX_RETRIES) {
            attempt++;
            status(false, message + "；3 秒后重连 (" + attempt + "/" + MAX_RETRIES + ")");
            try {
                Thread.sleep(3000);
            } catch (InterruptedException ignored) {
                return;
            }
            if (g == generation && !manualClose) startAttempt();
        } else {
            status(false, message + "；重连失败，请退出键盘后重试");
        }
    }

    @Override
    public void disconnect() {
        manualClose = true;
        connected = false;
        generation++;
        queue.clear();
        try {
            if (socket != null) socket.close();
        } catch (Exception ignored) {
        }
        socket = null;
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

    private void status(boolean c, String m) {
        Callback c2 = cb;
        if (c2 != null) c2.onStatus(c, m);
    }
}
