package com.pckey.emergency;

import android.bluetooth.BluetoothAdapter;
import android.bluetooth.BluetoothHidDevice;
import android.bluetooth.BluetoothManager;
import android.bluetooth.BluetoothProfile;
import android.content.Context;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;
import android.view.inputmethod.InputMethodInfo;
import android.view.inputmethod.InputMethodManager;

import java.io.File;

/** Runtime capability probes; never throws on unsupported hardware. */
public final class Capabilities {
    private Capabilities() {}

    public interface Callback {
        void onResult(boolean supported, String detail);
    }

    public static final class Result {
        public final boolean available;
        public final String detail;

        public Result(boolean available, String detail) {
            this.available = available;
            this.detail = detail;
        }
    }

    /** BluetoothHidDevice cannot be detected without binding the profile, so probe once. */
    public static void probeBluetoothHid(Context ctx, Callback cb) {
        BluetoothManager bm = (BluetoothManager) ctx.getSystemService(Context.BLUETOOTH_SERVICE);
        BluetoothAdapter adapter = bm == null ? null : bm.getAdapter();
        if (adapter == null) {
            cb.onResult(false, "本机没有蓝牙适配器");
            return;
        }
        boolean enabled;
        try {
            enabled = adapter.isEnabled();
        } catch (Throwable t) {
            cb.onResult(false, "缺少“附近设备”权限，请在系统设置中允许");
            return;
        }
        if (!enabled) {
            cb.onResult(false, "蓝牙未开启，请先打开蓝牙");
            return;
        }
        Handler main = new Handler(Looper.getMainLooper());
        final boolean[] done = {false};
        try {
            boolean started = adapter.getProfileProxy(ctx.getApplicationContext(),
                    new BluetoothProfile.ServiceListener() {
                        @Override
                        public void onServiceConnected(int profile, BluetoothProfile proxy) {
                            boolean ok = false;
                            String detail;
                            try {
                                ok = proxy instanceof BluetoothHidDevice;
                                detail = ok ? "系统提供 Bluetooth HID Device"
                                        : "系统未实现 HID Device Profile";
                            } catch (Throwable t) {
                                detail = "HID 类不可用：" + t.getClass().getSimpleName();
                            }
                            try {
                                adapter.closeProfileProxy(profile, proxy);
                            } catch (Exception ignored) {
                            }
                            synchronized (done) {
                                if (done[0]) return;
                                done[0] = true;
                            }
                            cb.onResult(ok, detail);
                        }

                        @Override
                        public void onServiceDisconnected(int profile) {
                        }
                    }, BluetoothProfile.HID_DEVICE);
            if (!started) {
                cb.onResult(false, "系统拒绝了 HID Device 配置连接");
                return;
            }
        } catch (SecurityException e) {
            cb.onResult(false, "缺少蓝牙权限，请在系统设置中允许附近设备");
            return;
        } catch (Throwable e) {
            cb.onResult(false, "HID 探测失败（该 ROM 可能未实现）："
                    + e.getClass().getSimpleName());
            return;
        }
        main.postDelayed(() -> {
            synchronized (done) {
                if (done[0]) return;
                done[0] = true;
            }
            cb.onResult(false, "HID 探测超时（部分 ROM 不开放该 Profile）");
        }, 4000);
    }

    public static Result usbHidGadget() {
        File hid = new File("/dev/hidg0");
        if (hid.exists()) {
            if (hid.canWrite()) {
                return new Result(true, "检测到可写 /dev/hidg0，USB HID 可用");
            }
            return new Result(false, "检测到 /dev/hidg0，但应用无写权限（需要 root 或厂商开放）");
        }
        File cfg = new File("/config/usb_gadget");
        if (cfg.exists()) {
            if (cfg.canWrite()) {
                return new Result(false, "configfs 可写，但未暴露 /dev/hidg0；需 root 配置 f_hid");
            }
            return new Result(false, "存在 configfs，但当前应用无写权限；需 root 配置 f_hid");
        }
        File udc = new File("/sys/class/udc");
        if (udc.exists()) {
            return new Result(false, "未检测到 USB HID gadget（零售机型通常不支持）");
        }
        return new Result(false, "未检测到 USB gadget 接口");
    }

    public static boolean imeEnabled(Context c) {
        // Android 15 blocks Settings.Secure.ENABLED_INPUT_METHODS for
        // targetSdk 34+, so ask the InputMethodManager instead.
        try {
            InputMethodManager imm = (InputMethodManager) c.getSystemService(
                    Context.INPUT_METHOD_SERVICE);
            if (imm != null) {
                for (InputMethodInfo info : imm.getEnabledInputMethodList()) {
                    if (c.getPackageName().equals(info.getPackageName())
                            && info.getServiceName() != null
                            && info.getServiceName().contains("KeyboardIme")) {
                        return true;
                    }
                }
            }
            return false;
        } catch (Throwable ignored) {
            return false;
        }
    }

    public static boolean imeSelected(Context c) {
        try {
            String cur = Settings.Secure.getString(c.getContentResolver(),
                    Settings.Secure.DEFAULT_INPUT_METHOD);
            return cur != null && cur.startsWith(c.getPackageName() + "/")
                    && cur.contains("KeyboardIme");
        } catch (Throwable ignored) {
            // Some Android 15 builds restrict this key for targetSdk 35.
            // Unknown is safer than crashing the hub.
            return false;
        }
    }

    public static boolean rotationLocked(Context c) {
        try {
            return Settings.System.getInt(c.getContentResolver(),
                    Settings.System.ACCELEROMETER_ROTATION, 1) == 0;
        } catch (Exception e) {
            return false;
        }
    }

    public static boolean bluetoothEnabled(Context c) {
        try {
            BluetoothManager bm = (BluetoothManager) c.getSystemService(Context.BLUETOOTH_SERVICE);
            return bm != null && bm.getAdapter() != null && bm.getAdapter().isEnabled();
        } catch (Throwable t) {
            return false;
        }
    }
}
