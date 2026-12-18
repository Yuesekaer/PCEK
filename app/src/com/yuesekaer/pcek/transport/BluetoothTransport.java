package com.yuesekaer.pcek.transport;

import android.bluetooth.BluetoothAdapter;
import android.bluetooth.BluetoothDevice;
import android.bluetooth.BluetoothHidDevice;
import android.bluetooth.BluetoothHidDeviceAppSdpSettings;
import android.bluetooth.BluetoothManager;
import android.bluetooth.BluetoothProfile;
import android.content.Context;
import android.os.Handler;
import android.os.Looper;

import com.yuesekaer.pcek.AppPrefs;

import java.util.List;
import java.util.Set;

/**
 * Registers the phone as a standard Bluetooth HID keyboard (BluetoothHidDevice,
 * API 28+). Windows uses its inbox HID driver; no PC software is required.
 */
public final class BluetoothTransport implements Transport, BluetoothProfile.ServiceListener {

    public static final String NAME = "PCEK";
    private static final String DESCRIPTION = "Emergency keyboard from Android";
    private static final String PROVIDER = "PCEK";

    /** Report ID 1, boot-compatible 8-byte keyboard report. */
    private static final byte[] REPORT_DESCRIPTOR = {
            0x05, 0x01, 0x09, 0x06, (byte) 0xA1, 0x01,
            (byte) 0x85, 0x01,
            0x05, 0x07, 0x19, (byte) 0xE0, 0x29, (byte) 0xE7,
            0x15, 0x00, 0x25, 0x01, 0x75, 0x01, (byte) 0x95, 0x08, (byte) 0x81, 0x02,
            (byte) 0x95, 0x01, 0x75, 0x08, (byte) 0x81, 0x01,
            (byte) 0x95, 0x06, 0x75, 0x08, 0x15, 0x00, 0x25, 0x65,
            0x05, 0x07, 0x19, 0x00, 0x29, 0x65, (byte) 0x81, 0x00,
            (byte) 0xC0
    };

    // Only one HID application can be active. Registration and teardown run on the main thread.
    private static BluetoothTransport active;
    private final Context ctx;
    private final AppPrefs prefs;
    private final Handler main = new Handler(Looper.getMainLooper());

    private BluetoothAdapter adapter;
    private BluetoothHidDevice hid;
    private BluetoothDevice host;
    private Callback cb;
    private boolean registered;
    private boolean closed;
    private boolean autoConnectTried;
    private int connectAttempt;

    public BluetoothTransport(Context ctx) {
        this.ctx = ctx.getApplicationContext();
        this.prefs = AppPrefs.get(ctx);
    }

    @Override
    public String id() {
        return "bt";
    }

    @Override
    public String label() {
        return "蓝牙 HID";
    }

    @Override
    public boolean isConnected() {
        return host != null && registered;
    }

    @Override
    public void connect(Callback callback) {
        if (prefs.btDisabled()) {
            callback.onStatus(false, "蓝牙键盘已停用");
            return;
        }
        if (active != null && active != this) active.disconnect();
        active = this;
        this.cb = callback;
        this.closed = false;
        this.autoConnectTried = false;
        BluetoothManager bm = (BluetoothManager) ctx.getSystemService(Context.BLUETOOTH_SERVICE);
        adapter = bm == null ? null : bm.getAdapter();
        if (adapter == null) {
            status(false, "本机没有蓝牙适配器");
            return;
        }
        boolean enabled;
        try {
            enabled = adapter.isEnabled();
        } catch (Throwable t) {
            status(false, "读取蓝牙状态失败（缺少“附近设备”权限）");
            return;
        }
        if (!enabled) {
            status(false, "蓝牙未开启，请先打开蓝牙");
            return;
        }
        try {
            if (!adapter.getProfileProxy(ctx, this, BluetoothProfile.HID_DEVICE)) {
                status(false, "系统拒绝连接 HID Device Profile");
            }
        } catch (SecurityException e) {
            status(false, "缺少“附近设备”权限，请在系统设置中允许");
        } catch (Exception e) {
            status(false, "蓝牙 HID 初始化失败：" + e.getClass().getSimpleName());
        }
    }

    @Override
    public void onServiceConnected(int profile, BluetoothProfile proxy) {
        if (closed) {
            safeCloseProxy(proxy);
            return;
        }
        if (!(proxy instanceof BluetoothHidDevice)) {
            safeCloseProxy(proxy);
            status(false, "本机系统未实现 Bluetooth HID Device");
            return;
        }
        hid = (BluetoothHidDevice) proxy;
        try {
            BluetoothHidDeviceAppSdpSettings sdp = new BluetoothHidDeviceAppSdpSettings(
                    NAME, DESCRIPTION, PROVIDER, (byte) 0x40, REPORT_DESCRIPTOR);
            boolean ok = hid.registerApp(sdp, null, null, ctx.getMainExecutor(), deviceCallback);
            if (!ok) status(false, "HID 应用注册被系统拒绝（部分 ROM 未开放）");
        } catch (SecurityException e) {
            status(false, "注册 HID 需要“附近设备”权限");
        } catch (Throwable e) {
            status(false, "注册 HID 失败（该 ROM 可能不支持）：" + e.getClass().getSimpleName());
        }
    }

    @Override
    public void onServiceDisconnected(int profile) {
        if (closed) return;
        main.removeCallbacksAndMessages(null);
        hid = null;
        registered = false;
        host = null;
        status(false, "蓝牙 HID 服务已断开");
    }

    private final BluetoothHidDevice.Callback deviceCallback = new BluetoothHidDevice.Callback() {
        @Override
        public void onAppStatusChanged(BluetoothDevice pluggedDevice, boolean isRegistered) {
            if (closed || hid == null) return;
            try {
                registered = isRegistered;
                if (!isRegistered) {
                    main.removeCallbacksAndMessages(null);
                    host = null;
                    status(false, "HID 应用已注销");
                    return;
                }
                try {
                    List<BluetoothDevice> connected = hid.getConnectedDevices();
                    if (connected != null && !connected.isEmpty()) {
                        host = connected.get(0);
                        prefs.setBtAddress(host.getAddress());
                        status(true, "已连接 " + deviceName(host));
                        return;
                    }
                } catch (Exception ignored) {
                }
                if (pluggedDevice != null) {
                    host = pluggedDevice;
                    status(false, "PC 已配对，正在建立连接…");
                    tryConnect(pluggedDevice);
                    return;
                }
                String pending = prefs.btPendingAddress();
                if (!pending.isEmpty()) {
                    BluetoothDevice d = findBonded(pending);
                    prefs.setBtPendingAddress("");
                    if (d != null) {
                        autoConnectTried = true;
                        status(false, "正在连接所选电脑…");
                        tryConnect(d);
                        return;
                    }
                }
                if (!autoConnectTried) {
                    autoConnectTried = true;
                    final String last = prefs.btAddress();
                    status(false, "HID 已就绪：等待 Windows 连接本机");
                    // Give Windows a moment to initiate first; only then try once.
                    main.postDelayed(() -> {
                        if (closed || host != null) return;
                        if (!last.isEmpty()) {
                            BluetoothDevice d = findBonded(last);
                            if (d != null) {
                                tryConnect(d);
                                return;
                            }
                        }
                        status(false, "HID 已就绪：等待 Windows 连接本机");
                    }, 1200L);
                    return;
                }
                status(false, "HID 已就绪：等待 Windows 连接本机");
            } catch (Throwable t) {
                status(false, "HID 状态回调异常：" + t.getClass().getSimpleName());
            }
        }

        @Override
        public void onConnectionStateChanged(BluetoothDevice device, int state) {
            if (closed || hid == null) return;
            try {
                if (state == BluetoothProfile.STATE_CONNECTED) {
                    host = device;
                    autoConnectTried = true;
                    prefs.setBtAddress(device.getAddress());
                    prefs.setBtPendingAddress("");
                    status(true, "已连接 " + deviceName(device));
                } else if (state == BluetoothProfile.STATE_DISCONNECTED) {
                    if (host == null || host.equals(device)) {
                        host = null;
                        status(false, "连接已断开，请在 Windows 重新连接，或点顶部⋯→重连");
                    }
                }
            } catch (Throwable t) {
                status(false, "蓝牙连接回调异常：" + t.getClass().getSimpleName());
            }
        }

        @Override
        public void onGetReport(BluetoothDevice device, byte type, byte id, int bufferSize) {
            try {
                hid.reportError(device, BluetoothHidDevice.ERROR_RSP_SUCCESS);
            } catch (Exception ignored) {
            }
        }

        @Override
        public void onSetReport(BluetoothDevice device, byte type, byte id, byte[] data) {
            try {
                hid.reportError(device, BluetoothHidDevice.ERROR_RSP_SUCCESS);
            } catch (Exception ignored) {
            }
        }

        @Override
        public void onSetProtocol(BluetoothDevice device, byte protocol) {
        }

        @Override
        public void onInterruptData(BluetoothDevice device, byte reportId, byte[] data) {
        }
    };

    /** Windows discovers the adapter name, not the HID SDP service name. */
    public static void applyAdapterName(Context ctx) {
        try {
            BluetoothManager bm = (BluetoothManager) ctx.getSystemService(Context.BLUETOOTH_SERVICE);
            BluetoothAdapter a = bm == null ? null : bm.getAdapter();
            if (a == null || !a.isEnabled()) return;
            AppPrefs p = AppPrefs.get(ctx);
            String current = a.getName();
            String saved = p.btOriginalName();
            if ((saved == null || saved.isEmpty())
                    && current != null && !current.isEmpty() && !NAME.equals(current)) {
                p.setBtOriginalName(current);
            }
            if (!NAME.equals(current)) a.setName(NAME);
        } catch (Throwable ignored) {
        }
    }

    public static void restoreAdapterName(Context ctx) {
        try {
            AppPrefs p = AppPrefs.get(ctx);
            String saved = p.btOriginalName();
            if (saved == null || saved.isEmpty()) return;
            BluetoothManager bm = (BluetoothManager) ctx.getSystemService(Context.BLUETOOTH_SERVICE);
            BluetoothAdapter a = bm == null ? null : bm.getAdapter();
            if (a == null || !a.isEnabled()) return;
            String current = a.getName();
            if (current == null) return;
            // Preserve a name the user changed during the session.
            if (!NAME.equals(current) || a.setName(saved)) p.setBtOriginalName("");
        } catch (Throwable ignored) {
        }
    }

    private void tryConnect(BluetoothDevice d) {
        if (closed || !registered || hid == null) return;
        try {
            int state = hid.getConnectionState(d);
            if (state == BluetoothProfile.STATE_CONNECTED) {
                host = d;
                status(true, "已连接 " + deviceName(d));
                return;
            }
            if (state == BluetoothProfile.STATE_CONNECTING) {
                status(false, "正在建立蓝牙连接…");
                return;
            }
        } catch (Throwable ignored) {
        }
        try {
            boolean accepted = hid.connect(d);
            final int attempt = ++connectAttempt;
            if (!accepted) {
                status(false, "Windows 未接受连接，请在 Windows 点击本机，或点顶部⋯→重连");
                return;
            }
            main.postDelayed(() -> {
                if (closed || host != null || attempt != connectAttempt) return;
                status(false, "连接未建立：请在 Windows 点击本机，或点顶部⋯→重连");
            }, 6000L);
        } catch (SecurityException e) {
            status(false, "连接需要“附近设备”权限");
        } catch (Exception e) {
            status(false, "发起连接失败：" + e.getClass().getSimpleName());
        }
    }

    private BluetoothDevice findBonded(String address) {
        try {
            Set<BluetoothDevice> bonded = adapter == null ? null : adapter.getBondedDevices();
            if (bonded == null) return null;
            for (BluetoothDevice d : bonded) {
                if (address.equalsIgnoreCase(d.getAddress())) return d;
            }
        } catch (Exception ignored) {
        }
        return null;
    }

    private String deviceName(BluetoothDevice d) {
        try {
            String n = d.getName();
            if (n != null && !n.isEmpty()) return n;
        } catch (Exception ignored) {
        }
        try {
            return d.getAddress();
        } catch (Exception e) {
            return "已配对设备";
        }
    }

    @Override
    public void sendState(int mods, int[] usages) {
        if (hid == null || host == null) return;
        byte[] r = new byte[8];
        r[0] = (byte) mods;
        int n = usages == null ? 0 : Math.min(usages.length, 6);
        for (int i = 0; i < n; i++) r[2 + i] = (byte) usages[i];
        try {
            hid.sendReport(host, 1, r);
        } catch (Exception ignored) {
        }
    }

    @Override
    public void sendReleaseAll() {
        sendState(0, new int[0]);
    }

    public static void stopKeyboard(Context context) {
        AppPrefs prefs = AppPrefs.get(context);
        prefs.setBtDisabled(true);
        prefs.setBtPendingAddress("");
        if (active != null) active.disconnect();
        else restoreAdapterName(context);
    }

    @Override
    public void disconnect() {
        if (closed) return;
        closed = true;
        if (active == this) active = null;
        cb = null;
        main.removeCallbacksAndMessages(null);
        if (hid != null) {
            if (host != null) {
                sendReleaseAll();
                try {
                    hid.disconnect(host);
                } catch (Exception ignored) {
                }
            }
            try {
                hid.unregisterApp();
            } catch (Exception ignored) {
            }
            safeCloseProxy(hid);
            hid = null;
        }
        host = null;
        registered = false;
        restoreAdapterName(ctx);
    }

    private void safeCloseProxy(BluetoothProfile proxy) {
        try {
            if (adapter != null) adapter.closeProfileProxy(BluetoothProfile.HID_DEVICE, proxy);
        } catch (Exception ignored) {
        }
    }

    private void status(boolean connected, String msg) {
        try {
            if (cb != null) cb.onStatus(connected, msg);
        } catch (Throwable ignored) {
        }
    }
}
