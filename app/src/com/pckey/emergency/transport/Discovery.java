package com.pckey.emergency.transport;

import org.json.JSONObject;

import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetSocketAddress;
import java.nio.charset.StandardCharsets;
import java.util.HashSet;
import java.util.Set;

/** Listens for the Windows receiver's UDP announcements (port 9092). */
public final class Discovery {
    public interface Listener {
        void onDevice(String name, String host, int port, boolean tokenRequired);
    }

    private DatagramSocket socket;
    private Thread thread;
    private volatile boolean running;
    private final Set<String> seen = new HashSet<>();

    public void start(Listener listener) {
        if (running) return;
        running = true;
        thread = new Thread(() -> {
            try {
                socket = new DatagramSocket(null);
                socket.setReuseAddress(true);
                socket.bind(new InetSocketAddress(9092));
                byte[] buf = new byte[1024];
                while (running) {
                    try {
                        DatagramPacket p = new DatagramPacket(buf, buf.length);
                        socket.receive(p);
                        String s = new String(p.getData(), 0, p.getLength(), StandardCharsets.UTF_8);
                        if (!s.startsWith("EKDISC ")) continue;
                        JSONObject o = new JSONObject(s.substring(7));
                        String host = p.getAddress().getHostAddress();
                        int port = o.optInt("port", 9090);
                        String name = o.optString("name", host);
                        boolean tok = o.optBoolean("token", true);
                        String key = host + ":" + port;
                        if (seen.add(key)) listener.onDevice(name, host, port, tok);
                    } catch (Exception ignored) {
                        // Ignore one malformed packet and keep listening.
                    }
                }
            } catch (Exception ignored) {
            }
        }, "discovery");
        thread.setDaemon(true);
        thread.start();
    }

    public void stop() {
        running = false;
        try {
            if (socket != null) socket.close();
        } catch (Exception ignored) {
        }
        socket = null;
    }
}
