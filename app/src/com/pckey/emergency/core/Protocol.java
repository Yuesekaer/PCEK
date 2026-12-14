package com.pckey.emergency.core;

import java.io.ByteArrayOutputStream;
import java.nio.charset.StandardCharsets;
import javax.crypto.Mac;
import javax.crypto.spec.SecretKeySpec;

/**
 * EmergencyKey wire protocol, shared with the Windows receiver.
 *
 * Frame (big endian, 22 bytes):
 *   0..1  'E','K'
 *   2     version (1)
 *   3     type
 *   4..7  sequence
 *   8     modifier bitmap
 *   9     pressed usage count (0..6)
 *   10..15 pressed usages
 *   16..21 truncated HMAC-SHA256 over bytes 0..15 (key = pairing token)
 */
public final class Protocol {
    private Protocol() {}

    // The APK builder and UI share these values with both transport handshakes.
    public static final String APP_VERSION = "2.0.2";
    public static final int APP_VERSION_CODE = 23;
    public static final int VERSION = 1;
    public static final int TYPE_HELLO = 1;
    public static final int TYPE_HELLO_ACK = 2;
    public static final int TYPE_KEY = 3;
    public static final int TYPE_RELEASE = 4;
    public static final int TYPE_PING = 5;
    public static final int TYPE_PONG = 6;

    public static final int HEADER = 16;
    public static final int MAC_LEN = 6;
    public static final int FRAME_LEN = 22;
    public static final int MAX_KEYS = 6;

    public static final class Frame {
        public final int type;
        public final int seq;
        public final int mods;
        public final int[] usages;

        Frame(int type, int seq, int mods, int[] usages) {
            this.type = type;
            this.seq = seq;
            this.mods = mods;
            this.usages = usages;
        }
    }

    public static byte[] keyFrame(int seq, int mods, int[] usages, byte[] token) {
        byte[] b = new byte[FRAME_LEN];
        b[0] = 'E';
        b[1] = 'K';
        b[2] = VERSION;
        b[3] = (byte) TYPE_KEY;
        putInt(b, 4, seq);
        b[8] = (byte) mods;
        int n = usages == null ? 0 : Math.min(usages.length, MAX_KEYS);
        b[9] = (byte) n;
        for (int i = 0; i < n; i++) b[10 + i] = (byte) usages[i];
        sign(b, token);
        return b;
    }

    public static byte[] controlFrame(int type, int seq, byte[] token) {
        byte[] b = new byte[FRAME_LEN];
        b[0] = 'E';
        b[1] = 'K';
        b[2] = VERSION;
        b[3] = (byte) type;
        putInt(b, 4, seq);
        sign(b, token);
        return b;
    }

    public static Frame parse(byte[] b, int len, byte[] token) {
        if (b == null || len != FRAME_LEN) return null;
        if (b[0] != 'E' || b[1] != 'K' || b[2] != VERSION) return null;
        if (!verify(b, token)) return null;
        int n = b[9] & 0xFF;
        if (n > MAX_KEYS) return null;
        int[] u = new int[n];
        for (int i = 0; i < n; i++) u[i] = b[10 + i] & 0xFF;
        return new Frame(b[3] & 0xFF, getInt(b, 4), b[8] & 0xFF, u);
    }

    public static byte[] handshake(String token) {
        return handshake(token, APP_VERSION);
    }

    public static byte[] handshake(String token, String version) {
        return ("EK2 " + version + " " + token + "\n").getBytes(StandardCharsets.UTF_8);
    }

    private static void sign(byte[] b, byte[] token) {
        byte[] mac = hmac(token, b, 0, HEADER);
        System.arraycopy(mac, 0, b, HEADER, MAC_LEN);
    }

    private static boolean verify(byte[] b, byte[] token) {
        byte[] mac = hmac(token, b, 0, HEADER);
        int diff = 0;
        for (int i = 0; i < MAC_LEN; i++) {
            diff |= (mac[i] ^ b[HEADER + i]) & 0xFF;
        }
        return diff == 0;
    }

    public static byte[] hmac(byte[] token, byte[] data, int off, int len) {
        byte[] key = token == null || token.length == 0 ? new byte[]{0x50, 0x4B} : token;
        try {
            Mac mac = Mac.getInstance("HmacSHA256");
            mac.init(new SecretKeySpec(key, "HmacSHA256"));
            mac.update(data, off, len);
            byte[] full = mac.doFinal();
            byte[] out = new byte[MAC_LEN];
            System.arraycopy(full, 0, out, 0, MAC_LEN);
            return out;
        } catch (Exception e) {
            throw new IllegalStateException("HMAC unavailable", e);
        }
    }

    public static byte[] concat(byte[]... parts) {
        try {
            ByteArrayOutputStream bos = new ByteArrayOutputStream();
            for (byte[] p : parts) if (p != null) bos.write(p);
            return bos.toByteArray();
        } catch (Exception e) {
            throw new IllegalStateException(e);
        }
    }

    private static void putInt(byte[] b, int off, int v) {
        b[off] = (byte) (v >>> 24);
        b[off + 1] = (byte) (v >>> 16);
        b[off + 2] = (byte) (v >>> 8);
        b[off + 3] = (byte) v;
    }

    private static int getInt(byte[] b, int off) {
        return ((b[off] & 0xFF) << 24) | ((b[off + 1] & 0xFF) << 16)
                | ((b[off + 2] & 0xFF) << 8) | (b[off + 3] & 0xFF);
    }
}
