package com.pckey.emergency.transport;

/** One PC link. All transports carry the same HID-style state. */
public interface Transport {
    String id();

    String label();

    void connect(Callback cb);

    void disconnect();

    boolean isConnected();

    void sendState(int mods, int[] usages);

    void sendReleaseAll();

    interface Callback {
        void onStatus(boolean connected, String message);

        default void onVersionMismatch(String remoteVersion, String localVersion) {
        }
    }
}
