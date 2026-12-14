package com.pckey.emergency.transport;

import android.content.Context;

import com.pckey.emergency.Capabilities;

import java.io.File;
import java.io.FileOutputStream;

/**
 * USB HID gadget output. Only works on kernels that expose /dev/hidg0 and
 * grant this process write access (rooted or vendor-enabled devices).
 */
public final class UsbGadgetTransport implements Transport {
    private Callback cb;
    private FileOutputStream out;
    private volatile boolean connected;

    @Override
    public String id() {
        return "usb";
    }

    @Override
    public String label() {
        return "USB HID";
    }

    @Override
    public boolean isConnected() {
        return connected;
    }

    @Override
    public void connect(Callback callback) {
        this.cb = callback;
        Capabilities.Result r = Capabilities.usbHidGadget();
        if (!r.available) {
            status(false, r.detail);
            return;
        }
        try {
            out = new FileOutputStream(new File("/dev/hidg0"));
            connected = true;
            status(true, "USB HID 已就绪：连接数据线后 PC 将识别为键盘");
        } catch (Exception e) {
            status(false, "打开 /dev/hidg0 失败：" + e.getClass().getSimpleName());
        }
    }

    @Override
    public void sendState(int mods, int[] usages) {
        if (!connected || out == null) return;
        byte[] r = new byte[8];
        r[0] = (byte) mods;
        int n = usages == null ? 0 : Math.min(usages.length, 6);
        for (int i = 0; i < n; i++) r[2 + i] = (byte) usages[i];
        try {
            out.write(r);
            out.flush();
        } catch (Exception ignored) {
        }
    }

    @Override
    public void sendReleaseAll() {
        sendState(0, new int[0]);
    }

    @Override
    public void disconnect() {
        connected = false;
        try {
            if (out != null) out.close();
        } catch (Exception ignored) {
        }
        out = null;
    }

    private void status(boolean c, String m) {
        if (cb != null) cb.onStatus(c, m);
    }
}
