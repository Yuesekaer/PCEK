package com.yuesekaer.pcek;

import android.Manifest;
import android.app.Activity;
import android.bluetooth.BluetoothAdapter;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;
import android.widget.Toast;

import com.yuesekaer.pcek.core.KeyEngine;
import com.yuesekaer.pcek.transport.AdbTransport;
import com.yuesekaer.pcek.transport.BluetoothTransport;
import com.yuesekaer.pcek.transport.NetworkTransport;
import com.yuesekaer.pcek.transport.Transport;
import com.yuesekaer.pcek.transport.UsbGadgetTransport;
import com.yuesekaer.pcek.view.KeyboardView;

/** Full-screen landscape desktop keyboard with a channel transport behind it. */
public final class KeyboardActivity extends Activity {

    private AppPrefs prefs;
    private String channel;
    private Transport transport;
    private KeyboardView keyboard;
    private KeyEngine engine;
    private FrameLayout content;
    private TextView statusText;
    private View statusDot;
    private View topBar;
    private TextView handle;
    private TextView layoutBtn;
    private TextView symbolBtn;

    private final Handler handler = new Handler(Looper.getMainLooper());
    private boolean barVisible;
    private boolean orientationHintShown;
    private boolean versionWarned;

    private int rawL, rawT, rawR, rawB;

    private final Runnable hideBar = () -> {
        if (topBar == null) return;
        barVisible = false;
        topBar.animate().alpha(0f).setDuration(160).withEndAction(() -> {
            if (!barVisible) topBar.setVisibility(View.GONE);
        }).start();
        handle.setVisibility(View.VISIBLE);
    };

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        try {
            setup();
        } catch (Throwable t) {
            CrashLog.log(this, t);
            showFatal(t);
        }
    }

    private void setup() {
        Ui.applyTheme(this);
        Ui.applySystemBarAppearance(getWindow());
        prefs = AppPrefs.get(this);
        channel = getIntent().getStringExtra("channel");
        if (channel == null) channel = prefs.lastChannel();
        if ("bt".equals(channel) && prefs.btDisabled()) {
            finish();
            return;
        }

        // The manifest already declares sensorLandscape. Do not call
        // setRequestedOrientation() here: on some OEM ROMs an activity that is
        // not considered fully opaque throws "Only fullscreen opaque activities
        // can request orientation" at this exact point.
        Window w = getWindow();
        w.setStatusBarColor(Color.TRANSPARENT);
        w.setNavigationBarColor(Color.TRANSPARENT);
        w.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        try {
            hideSystemBars();
        } catch (Throwable ignored) {
        }

        setContentView(buildUi());
        updateSymbolButton();
        applyFlip();
        connectTransport();
        // Keep the keycaps unobstructed. The status/control strip opens from
        // the small handle at the top edge and hides itself again.
        if (topBar != null) topBar.setVisibility(View.GONE);
        if (handle != null) handle.setVisibility(View.VISIBLE);
    }

    private void showFatal(Throwable t) {
        try {
            android.widget.ScrollView sv = new android.widget.ScrollView(this);
            sv.setBackgroundColor(Ui.BG);
            TextView tv = new TextView(this);
            tv.setText("键盘界面启动失败\n\n" + android.util.Log.getStackTraceString(t)
                    + "\n请返回主界面改用其他通道，并把以上信息反馈给开发者。");
            tv.setTextColor(Ui.TEXT);
            tv.setTextSize(12);
            tv.setTextIsSelectable(true);
            tv.setPadding(dp(18), dp(18), dp(18), dp(18));
            sv.addView(tv);
            setContentView(sv);
        } catch (Throwable ignored) {
        }
    }

    @Override
    protected void onResume() {
        super.onResume();
        if ("bt".equals(channel) && prefs.btDisabled()) {
            finish();
            return;
        }
        try {
            hideSystemBars();
        } catch (Throwable ignored) {
        }
        if (!orientationHintShown && Capabilities.rotationLocked(this)
                && getResources().getConfiguration().orientation
                != android.content.res.Configuration.ORIENTATION_LANDSCAPE) {
            orientationHintShown = true;
            Toast.makeText(this,
                    "系统已锁定自动旋转。若键盘方向不对，请开启系统“自动旋转”后再进入。",
                    Toast.LENGTH_LONG).show();
        }
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) {
            try {
                hideSystemBars();
            } catch (Throwable ignored) {
            }
        }
    }

    @Override
    protected void onPause() {
        super.onPause();
        if (engine != null) engine.releaseAll();
        if (keyboard != null) keyboard.cancelTouches();
    }

    @Override
    protected void onDestroy() {
        super.onDestroy();
        handler.removeCallbacksAndMessages(null);
        if (engine != null) engine.releaseAll();
        if (transport != null) transport.disconnect();
    }

    // ------------------------------------------------------------------ UI

    private View buildUi() {
        FrameLayout root = new FrameLayout(this);
        root.setBackgroundColor(Ui.BG);

        content = new FrameLayout(this);
        root.addView(content, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));

        keyboard = new KeyboardView(this);
        keyboard.setLayout87(prefs.layout87());
        keyboard.setEdgeGuardDp(prefs.edgeGuardDp());
        engine = new KeyEngine(new KeyEngine.Output() {
            @Override
            public void state(int mods, int[] usages) {
                if (transport != null) transport.sendState(mods, usages);
            }

            @Override
            public void key(int usage, boolean down, int mods) {
                // Hardware HID transports carry full state, not semantic key events.
            }

            @Override
            public void releaseAll() {
                if (transport != null) transport.sendReleaseAll();
            }
        });
        engine.setOneShotEnabled(prefs.oneShot());
        keyboard.setEngine(engine);
        content.addView(keyboard, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));

        topBar = buildTopBar();
        FrameLayout.LayoutParams barLp = new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT,
                Gravity.TOP | Gravity.CENTER_HORIZONTAL);
        barLp.topMargin = dp(6);
        content.addView(topBar, barLp);

        handle = new TextView(this);
        handle.setText("⋯");
        handle.setTextSize(13);
        handle.setTextColor(Ui.MUTED);
        handle.setGravity(Gravity.CENTER);
        handle.setBackground(Ui.roundStroke(Ui.CARD, 9, Ui.HAIRLINE, 1, this));
        handle.setClickable(true);
        handle.setOnClickListener(v -> {
            showBar();
            scheduleHide();
        });
        FrameLayout.LayoutParams hLp = new FrameLayout.LayoutParams(dp(52), dp(18),
                Gravity.TOP | Gravity.CENTER_HORIZONTAL);
        hLp.topMargin = dp(2);
        content.addView(handle, hLp);
        handle.setVisibility(View.GONE);

        root.setOnApplyWindowInsetsListener((v, insets) -> {
            applyInsets(insets);
            return insets;
        });
        return root;
    }

    private View buildTopBar() {
        LinearLayout bar = Ui.row(this);
        bar.setBackground(Ui.round(Ui.CARD, 14, this));
        bar.setPadding(dp(10), dp(6), dp(8), dp(6));

        statusDot = new View(this);
        statusDot.setBackground(Ui.round(Ui.AMBER, 5, this));
        LinearLayout.LayoutParams dotLp = new LinearLayout.LayoutParams(dp(8), dp(8));
        dotLp.rightMargin = dp(7);
        bar.addView(statusDot, dotLp);

        statusText = Ui.tv(this, "正在连接…", 11, Ui.TEXT, false);
        statusText.setSingleLine(true);
        statusText.setEllipsize(android.text.TextUtils.TruncateAt.END);
        LinearLayout.LayoutParams stLp = new LinearLayout.LayoutParams(dp(150),
                ViewGroup.LayoutParams.WRAP_CONTENT);
        // Reserve room for all actions on compact screens.
        stLp.weight = 1;
        stLp.rightMargin = dp(8);
        bar.addView(statusText, stLp);

        layoutBtn = tool("87 键", this::toggleLayout);
        layoutBtn.setText(prefs.layout87() ? "87 键" : "61 键");
        bar.addView(layoutBtn);
        symbolBtn = tool("符号", this::toggleSymbol);
        bar.addView(symbolBtn);
        if ("bt".equals(channel)) bar.addView(tool("配对", this::requestPairing));
        bar.addView(tool("翻转", this::toggleFlip));
        bar.addView(tool("重连", this::reconnectTransport));
        bar.addView(tool("释放", this::releaseAll));
        if ("bt".equals(channel)) {
            bar.addView(tool("停用键盘", this::stopBluetoothKeyboard));
        } else {
            bar.addView(tool("退出", this::finish));
        }
        return bar;
    }

    private void toggleSymbol() {
        engine.setSymbolLayer(!engine.isSymbolLayer());
        updateSymbolButton();
        keyboard.invalidate();
        showBar();
        scheduleHide();
    }

    private void updateSymbolButton() {
        if (symbolBtn == null) return;
        boolean on = engine != null && engine.isSymbolLayer();
        symbolBtn.setTextColor(on ? Ui.ACCENT_DARK : Ui.TEXT);
        symbolBtn.setBackground(Ui.round(on ? Ui.ACCENT : Ui.CARD_HI, 8, this));
    }

    private TextView tool(String label, Runnable action) {
        TextView t = Ui.tv(this, label, 11, Ui.TEXT, true);
        t.setGravity(Gravity.CENTER);
        t.setPadding(dp(9), dp(6), dp(9), dp(6));
        t.setBackground(Ui.round(Ui.CARD_HI, 8, this));
        t.setClickable(true);
        t.setOnClickListener(v -> action.run());
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        lp.leftMargin = dp(6);
        t.setLayoutParams(lp);
        return t;
    }

    private void showBar() {
        barVisible = true;
        topBar.setVisibility(View.VISIBLE);
        topBar.animate().alpha(1f).setDuration(120).start();
        handle.setVisibility(View.GONE);
    }

    private void scheduleHide() {
        handler.removeCallbacks(hideBar);
        handler.postDelayed(hideBar, 4000);
    }

    // ------------------------------------------------------------------ system

    @SuppressWarnings("deprecation")
    private void hideSystemBars() {
        Window w = getWindow();
        if (Build.VERSION.SDK_INT >= 30) {
            WindowInsetsController c = w.getInsetsController();
            if (c != null) {
                c.hide(WindowInsets.Type.statusBars() | WindowInsets.Type.navigationBars());
                c.setSystemBarsBehavior(
                        WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
            }
        } else {
            w.getDecorView().setSystemUiVisibility(
                    View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
                            | View.SYSTEM_UI_FLAG_FULLSCREEN
                            | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                            | View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                            | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
                            | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
        }
    }

    @SuppressWarnings("deprecation")
    private void applyInsets(WindowInsets insets) {
        try {
            int l = 0, t = 0, r = 0, b = 0;
            if (Build.VERSION.SDK_INT >= 30) {
                android.graphics.Insets i = insets.getInsets(
                        WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout());
                l = i.left;
                t = i.top;
                r = i.right;
                b = i.bottom;
            } else {
                l = insets.getSystemWindowInsetLeft();
                t = insets.getSystemWindowInsetTop();
                r = insets.getSystemWindowInsetRight();
                b = insets.getSystemWindowInsetBottom();
                if (insets.getDisplayCutout() != null) {
                    android.view.DisplayCutout dc = insets.getDisplayCutout();
                    l = Math.max(l, dc.getSafeInsetLeft());
                    t = Math.max(t, dc.getSafeInsetTop());
                    r = Math.max(r, dc.getSafeInsetRight());
                    b = Math.max(b, dc.getSafeInsetBottom());
                }
            }
            rawL = l;
            rawT = t;
            rawR = r;
            rawB = b;
            updateSafeArea();
        } catch (Throwable ignored) {
            // Never let an OEM inset quirk take down the keyboard.
        }
    }

    private void updateSafeArea() {
        boolean f = prefs.flip180();
        float vl = f ? rawR : rawL;
        float vr = f ? rawL : rawR;
        float vt = (f ? rawB : rawT) + dp(22);
        float vb = f ? rawT : rawB;
        keyboard.setSafeInsets(vl, vt, vr, vb);
    }

    private void applyFlip() {
        content.setRotation(prefs.flip180() ? 180f : 0f);
        if (keyboard != null) updateSafeArea();
    }

    // ------------------------------------------------------------------ actions

    private void toggleLayout() {
        engine.releaseAll();
        boolean is87 = !prefs.layout87();
        prefs.setLayout87(is87);
        keyboard.setLayout87(is87);
        layoutBtn.setText(is87 ? "87 键" : "61 键");
        updateStatus(transport != null && transport.isConnected(), statusLine());
    }

    private void toggleFlip() {
        prefs.setFlip180(!prefs.flip180());
        applyFlip();
        showBar();
        scheduleHide();
    }

    private void stopBluetoothKeyboard() {
        keyboard.cancelTouches();
        engine.releaseAll();
        BluetoothTransport.stopKeyboard(this);
        transport = null;
        Toast.makeText(this, "蓝牙键盘已停用，系统蓝牙保持不变", Toast.LENGTH_SHORT).show();
        finish();
    }

    private void requestPairing() {
        if (prefs.btDisabled() || isFinishing()) return;
        if (Build.VERSION.SDK_INT >= 31
                && checkSelfPermission(Manifest.permission.BLUETOOTH_ADVERTISE)
                != PackageManager.PERMISSION_GRANTED) {
            requestPermissions(new String[]{Manifest.permission.BLUETOOTH_ADVERTISE}, 8);
            return;
        }
        BluetoothTransport.applyAdapterName(this);
        try {
            Intent i = new Intent(BluetoothAdapter.ACTION_REQUEST_DISCOVERABLE);
            i.putExtra(BluetoothAdapter.EXTRA_DISCOVERABLE_DURATION, 300);
            startActivity(i);
        } catch (Throwable t) {
            Toast.makeText(this, "无法打开可发现模式，请到系统蓝牙设置中开启", Toast.LENGTH_LONG).show();
        }
    }

    @Override
    public void onRequestPermissionsResult(int requestCode, String[] permissions, int[] results) {
        super.onRequestPermissionsResult(requestCode, permissions, results);
        if (requestCode == 8) {
            if (Build.VERSION.SDK_INT < 31
                    || checkSelfPermission(Manifest.permission.BLUETOOTH_ADVERTISE)
                    == PackageManager.PERMISSION_GRANTED) {
                requestPairing();
            } else {
                Toast.makeText(this, "未获得“附近设备”权限，无法开启可发现模式",
                        Toast.LENGTH_LONG).show();
            }
        }
    }

    private void reconnectTransport() {
        if (isFinishing()) return;
        if (transport != null) {
            try { transport.disconnect(); } catch (Throwable ignored) { }
            transport = null;
        }
        connectTransport();
        showBar();
        scheduleHide();
    }

    private void releaseAll() {
        engine.releaseAll();
        keyboard.cancelTouches();
        Toast.makeText(this, "已释放全部按键", Toast.LENGTH_SHORT).show();
    }

    private String statusLine() {
        if (transport == null) return "未连接";
        if (transport.isConnected()) return channelName() + " 已连接";
        return channelName() + " 连接中…";
    }

    private String channelName() {
        switch (channel) {
            case "bt": return "蓝牙 HID";
            case "usb": return "USB HID";
            case "adb": return "ADB 转发";
            case "net": return "局域网";
            default: return channel;
        }
    }

    private void updateStatus(boolean connected, String message) {
        if (statusText == null) return;
        statusText.setText(message);
        int tone = connected ? Ui.GREEN : Ui.AMBER;
        statusDot.setBackground(Ui.round(tone, 5, this));
        if (handle != null) {
            handle.setTextColor(tone);
            handle.setBackground(Ui.roundStroke(Ui.CARD, 9, tone, 1, this));
        }
    }

    private void connectTransport() {
        versionWarned = false;
        try {
            switch (channel) {
                case "usb": transport = new UsbGadgetTransport(); break;
                case "adb": transport = new AdbTransport(prefs.adbPort(), prefs.netToken()); break;
                case "net":
                    transport = new NetworkTransport(prefs.netHost(), prefs.netPort(), prefs.netToken());
                    break;
                case "bt":
                default:
                    transport = new BluetoothTransport(this);
                    channel = "bt";
                    break;
            }
            transport.connect(new Transport.Callback() {
                @Override
                public void onStatus(boolean connected, String message) {
                    runOnUiThread(() -> updateStatus(connected, message));
                }

                @Override
                public void onVersionMismatch(String remoteVersion, String localVersion) {
                    runOnUiThread(() -> showVersionWarning(remoteVersion, localVersion));
                }
            });
        } catch (Throwable t) {
            CrashLog.log(this, t);
            updateStatus(false, "通道初始化失败：" + t.getClass().getSimpleName()
                    + "，请返回改用网络/ADB/输入法");
        }
    }

    private void showVersionWarning(String remoteVersion, String localVersion) {
        if (versionWarned || isFinishing()) return;
        versionWarned = true;
        LinearLayout body = Ui.col(this);
        TextView text = Ui.tv(this,
                "手机 PCEK 是 v" + localVersion + "，连接的接收器是 v" + remoteVersion +
                        "。版本不一致可能导致握手、令牌或显示异常。\n\n可以继续使用，但建议把两端更新到同一版本。",
                12.5f, Ui.TEXT, false);
        text.setLineSpacing(dp(3), 1f);
        body.addView(text);
        final android.app.Dialog d = Ui.sheet(this, "版本不一致", body);
        LinearLayout actions = Ui.sheetActions(this);
        actions.addView(Ui.sheetButton(this, "关闭", false, d::dismiss));
        LinearLayout.LayoutParams gap = new LinearLayout.LayoutParams(-2, -2);
        gap.leftMargin = dp(8);
        actions.addView(Ui.sheetButton(this, "仍然使用", true, d::dismiss), gap);
        body.addView(actions);
        d.show();
    }

    private int dp(int v) {
        return Ui.dp(this, v);
    }
}
