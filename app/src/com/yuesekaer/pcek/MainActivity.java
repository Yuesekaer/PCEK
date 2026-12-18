package com.yuesekaer.pcek;

import android.Manifest;
import android.app.Activity;
import android.app.AlertDialog;
import android.app.Dialog;
import android.bluetooth.BluetoothAdapter;
import android.bluetooth.BluetoothDevice;
import android.bluetooth.BluetoothManager;
import android.content.BroadcastReceiver;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.pm.PackageManager;
import android.graphics.Typeface;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.view.inputmethod.InputMethodManager;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;

import com.yuesekaer.pcek.transport.BluetoothTransport;
import com.yuesekaer.pcek.transport.Discovery;
import com.yuesekaer.pcek.view.ChannelGlyph;

import java.util.ArrayList;
import java.util.List;
import java.util.Set;

/** Connection hub: channel status, layout choice, pairing/网络 configuration. */
public final class MainActivity extends Activity {

    /** USB HID is retained in code but hidden for this release. */
    private static final boolean SHOW_USB_HID = false;

    private AppPrefs prefs;
    private String selected = "bt";
    private enum BtState {
        NO_ADAPTER("本机没有蓝牙适配器"), PERMISSION("需要“附近设备”权限"),
        OFF("蓝牙未开启"), STOPPED("蓝牙键盘已停用"), CHECKING("正在检测蓝牙 HID…"),
        READY("蓝牙 HID 可用"), UNCONFIRMED("HID 支持情况待确认");

        final String label;
        BtState(String label) { this.label = label; }
    }

    private BtState btState = BtState.CHECKING;
    private int btProbeGeneration;
    private Runnable updateBtSheet;

    private ChannelCard cardBt, cardUsb, cardAdb, cardNet, cardIme;
    private TextView summaryTitle, summarySub, startBtn, seg87, seg61;
    private TextView summaryState;
    private Discovery discovery;
    private boolean btPermissionRequestInFlight;
    private boolean builtDark;
    private boolean btStateReceiverRegistered;

    private final BroadcastReceiver btStateReceiver = new BroadcastReceiver() {
        @Override
        public void onReceive(Context context, Intent intent) {
            if (BluetoothAdapter.ACTION_STATE_CHANGED.equals(intent.getAction())) probeBluetooth();
        }
    };

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        Ui.applyTheme(this);
        Ui.applySystemBarAppearance(getWindow());
        builtDark = Ui.isDark();
        prefs = AppPrefs.get(this);
        selected = prefs.lastChannel();
        if (!SHOW_USB_HID && "usb".equals(selected)) selected = "bt";
        Window w = getWindow();
        w.setStatusBarColor(Ui.BG);
        w.setNavigationBarColor(Ui.BG);
        setContentView(buildUi());
        Ui.applySystemBarAppearance(getWindow());
        if (Build.VERSION.SDK_INT >= 31 && !hasBtPermissions()
                && !prefs.btPermissionAsked()) {
            requestBtPermission();
        }
    }

    private boolean hasBtPermissions() {
        if (Build.VERSION.SDK_INT < 31) return true;
        return checkSelfPermission(Manifest.permission.BLUETOOTH_CONNECT)
                == PackageManager.PERMISSION_GRANTED;
    }

    private boolean hasAdvertisePermission() {
        if (Build.VERSION.SDK_INT < 31) return true;
        return checkSelfPermission(Manifest.permission.BLUETOOTH_ADVERTISE)
                == PackageManager.PERMISSION_GRANTED;
    }

    private void requestBtPermission() {
        if (Build.VERSION.SDK_INT < 31 || hasBtPermissions()) return;
        if (btPermissionRequestInFlight) return;
        btPermissionRequestInFlight = true;
        prefs.setBtPermissionAsked(true);
        requestPermissions(new String[]{Manifest.permission.BLUETOOTH_CONNECT}, 7);
    }

    @Override
    protected void onResume() {
        super.onResume();
        Ui.applySystemBarAppearance(getWindow());
        if (prefs != null && builtDark != prefs.darkTheme()) {
            recreate();
            return;
        }
        if (!btStateReceiverRegistered) {
            IntentFilter filter = new IntentFilter(BluetoothAdapter.ACTION_STATE_CHANGED);
            if (Build.VERSION.SDK_INT >= 33) {
                // Bluetooth broadcasts can originate from a privileged non-system UID.
                // Read adapter state directly rather than trusting the broadcast extras.
                registerReceiver(btStateReceiver, filter, Context.RECEIVER_EXPORTED);
            } else {
                registerReceiver(btStateReceiver, filter);
            }
            btStateReceiverRegistered = true;
        }
        probeBluetooth();
    }

    @Override
    protected void onPause() {
        super.onPause();
        ++btProbeGeneration;
        if (btStateReceiverRegistered) {
            try {
                unregisterReceiver(btStateReceiver);
            } catch (Throwable ignored) {
            }
            btStateReceiverRegistered = false;
        }
    }

    @Override
    protected void onDestroy() {
        super.onDestroy();
        updateBtSheet = null;
        if (discovery != null) discovery.stop();
    }

    @Override
    public void onRequestPermissionsResult(int requestCode, String[] permissions, int[] results) {
        super.onRequestPermissionsResult(requestCode, permissions, results);
        if (requestCode == 7) {
            btPermissionRequestInFlight = false;
            probeBluetooth();
        } else if (requestCode == 8) {
            if (prefs.btDisabled()) return;
            if (hasAdvertisePermission() && btBlocker() == null) {
                BluetoothTransport.applyAdapterName(this);
                requestDiscoverableNow();
            } else {
                Toast.makeText(this, "未获得“附近设备”权限，无法开启可发现模式",
                        Toast.LENGTH_LONG).show();
            }
        }
    }

    // ------------------------------------------------------------------ UI

    private View buildUi() {
        ScrollView sv = new ScrollView(this);
        sv.setFillViewport(true);
        sv.setBackground(Ui.gradient(this));
        Ui.applySystemBarPadding(sv);

        LinearLayout root = Ui.col(this);
        root.setPadding(dp(22), dp(26), dp(22), dp(34));
        sv.addView(root, new ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT));

        LinearLayout header = Ui.row(this);
        android.widget.ImageView mark = new android.widget.ImageView(this);
        mark.setImageResource(getResources().getIdentifier(
                "app_icon", "drawable", getPackageName()));
        mark.setScaleType(android.widget.ImageView.ScaleType.FIT_CENTER);
        LinearLayout.LayoutParams markLp = new LinearLayout.LayoutParams(dp(52), dp(52));
        markLp.rightMargin = dp(13);
        header.addView(mark, markLp);

        LinearLayout headCol = Ui.col(this);
        TextView title = Ui.tv(this, "PCEK", 26, Ui.TEXT, true);
        headCol.addView(title);
        TextView sub = Ui.tv(this, "PC Emergency Keyboard",
                12f, Ui.MUTED, false);
        headCol.addView(sub, lp(-1, -2, 0, 2, 0, 0));
        header.addView(headCol, new LinearLayout.LayoutParams(0,
                ViewGroup.LayoutParams.WRAP_CONTENT, 1f));

        TextView badge = Ui.mono(this, Ui.VERSION, 9.5f, Ui.DIM, false);
        badge.setBackground(Ui.roundStroke(0x00000000, 9, Ui.HAIRLINE, 1, this));
        badge.setPadding(dp(8), dp(5), dp(8), dp(5));
        header.addView(badge);
        root.addView(header, lp(-1, -2, 0, 0, 0, 18));

        LinearLayout summary = Ui.col(this);
        summary.setBackground(Ui.roundStroke(Ui.CARD, Ui.RADIUS_CARD, Ui.HAIRLINE, 1, this));
        summary.setPadding(dp(16), dp(15), dp(16), dp(15));

        LinearLayout sumTop = Ui.row(this);
        TextView sumLabel = Ui.mono(this, "当前通道", 9.5f, Ui.DIM, false);
        sumLabel.setLetterSpacing(0.10f);
        sumTop.addView(sumLabel, new LinearLayout.LayoutParams(0,
                ViewGroup.LayoutParams.WRAP_CONTENT, 1f));
        View stateDot = new View(this);
        stateDot.setBackground(Ui.round(Ui.ACCENT, 4, this));
        LinearLayout.LayoutParams sDotLp = new LinearLayout.LayoutParams(dp(7), dp(7));
        sDotLp.rightMargin = dp(6);
        sumTop.addView(stateDot, sDotLp);
        summaryState = Ui.mono(this, "当前选择", 9.5f, Ui.ACCENT, false);
        sumTop.addView(summaryState);
        summary.addView(sumTop);

        summaryTitle = Ui.tv(this, "", 20, Ui.TEXT, true);
        summary.addView(summaryTitle, lp(-1, -2, 0, 7, 0, 0));
        summarySub = Ui.tv(this, "", 12, Ui.MUTED, false);
        summarySub.setMaxLines(2);
        summary.addView(summarySub, lp(-1, -2, 0, 4, 0, 0));
        root.addView(summary, lp(-1, -2, 0, 0, 0, 22));

        root.addView(section("选择连接方式"));
        cardBt = addCard(root, "bt", "蓝牙 HID", "Windows 免驱直连 · 首选");
        if (SHOW_USB_HID) {
            cardUsb = addCard(root, "usb", "USB HID", "需内核 gadget 支持（多数机型不可用）");
        }
        cardAdb = addCard(root, "adb", "ADB 转发", "需 USB 调试 · 配合 PC 接收器");
        cardNet = addCard(root, "net", "局域网", "需 PC 接收器 · 支持自动发现");
        cardIme = addCard(root, "ime", "全屏输入法", "离线保底 · 配合远程桌面工具");

        root.addView(section("键盘布局"));
        LinearLayout seg = Ui.row(this);
        seg.setBackground(Ui.roundStroke(Ui.CARD, Ui.RADIUS_CARD, Ui.HAIRLINE, 1, this));
        seg.setPadding(dp(4), dp(4), dp(4), dp(4));
        seg87 = segment("87 键 TKL", true);
        seg61 = segment("61 键 60%", false);
        seg.addView(seg87, new LinearLayout.LayoutParams(0, dp(52), 1f));
        seg.addView(seg61, new LinearLayout.LayoutParams(0, dp(52), 1f));
        root.addView(seg, lp(-1, -2, 0, 0, 0, 9));
        TextView layoutHint = Ui.tv(this,
                "87 键：F 区、导航区、独立方向键直接可用；61 键：通过 Fn 层访问，体积更紧凑。两种布局均不含数字小键盘。",
                11.5f, Ui.DIM, false);
        root.addView(layoutHint, lp(-1, -2, 0, 0, 0, 20));

        startBtn = Ui.button(this, "开始键盘输入", true);
        startBtn.setTextSize(16);
        startBtn.setOnClickListener(v -> startSelected());
        root.addView(startBtn, lp(-1, dp(58), 0, 0, 0, 12));

        LinearLayout tools = Ui.row(this);
        TextView settings = Ui.button(this, "设置", false);
        TextView help = Ui.button(this, "使用帮助", false);
        settings.setOnClickListener(v -> startActivity(new Intent(this, SettingsActivity.class)));
        help.setOnClickListener(v -> startActivity(new Intent(this, HelpActivity.class)));
        LinearLayout.LayoutParams half = new LinearLayout.LayoutParams(0, dp(48), 1f);
        tools.addView(settings, half);
        LinearLayout.LayoutParams half2 = new LinearLayout.LayoutParams(0, dp(48), 1f);
        half2.leftMargin = dp(10);
        tools.addView(help, half2);
        root.addView(tools);

        root.addView(Ui.byLink(this), lp(-1, -2, 0, 22, 0, 0));
        TextView foot = Ui.tv(this, "PCEK · v" + Ui.VERSION, 10.5f, Ui.DIM, false);
        foot.setGravity(Gravity.CENTER);
        root.addView(foot, lp(-1, -2, 0, 8, 0, 0));
        return sv;
    }

    private TextView section(String s) {
        TextView t = Ui.tv(this, s, 13, Ui.TEXT, true);
        t.setLetterSpacing(0);
        t.setPadding(dp(4), dp(10), 0, dp(10));
        return t;
    }

    private TextView segment(String label, boolean first) {
        TextView t = Ui.tv(this, label, 13.5f, Ui.MUTED, true);
        t.setGravity(Gravity.CENTER);
        t.setClickable(true);
        t.setOnClickListener(v -> {
            prefs.setLayout87(first);
            updateSegments();
        });
        Ui.press(t);
        return t;
    }

    private void updateSegments() {
        boolean is87 = prefs.layout87();
        styleSegment(seg87, is87);
        styleSegment(seg61, !is87);
    }

    private void styleSegment(TextView t, boolean on) {
        t.setTextColor(on ? Ui.ACCENT_DARK : Ui.MUTED);
        t.setBackground(on ? Ui.round(Ui.ACCENT, 22, this) : null);
    }

    private ChannelCard addCard(LinearLayout root, String id,
                                String title, String desc) {
        ChannelCard c = new ChannelCard(id, title, desc);
        root.addView(c.root, lp(-1, -2, 0, 0, 0, 9));
        return c;
    }

    private final class ChannelCard {
        final String id;
        final LinearLayout root;
        final TextView status;
        final TextView titleView;
        final View dot;
        final ChannelGlyph glyph;

        ChannelCard(String id, String title, String desc) {
            this.id = id;
            root = Ui.row(MainActivity.this);
            root.setBackground(Ui.roundStroke(Ui.CARD, Ui.RADIUS_CARD, Ui.HAIRLINE, 1, MainActivity.this));
            root.setPadding(dp(18), dp(16), dp(14), dp(16));

            glyph = new ChannelGlyph(MainActivity.this, id);
            LinearLayout.LayoutParams glyphLp = new LinearLayout.LayoutParams(dp(40), dp(40));
            glyphLp.rightMargin = dp(12);
            root.addView(glyph, glyphLp);

            LinearLayout col = Ui.col(MainActivity.this);
            LinearLayout titleRow = Ui.row(MainActivity.this);
            titleView = Ui.tv(MainActivity.this, title, 15.5f, Ui.TEXT, true);
            titleRow.addView(titleView, new LinearLayout.LayoutParams(0,
                    ViewGroup.LayoutParams.WRAP_CONTENT, 1f));
            dot = new View(MainActivity.this);
            dot.setBackground(Ui.round(Ui.MUTED, 4, MainActivity.this));
            titleRow.addView(dot, new LinearLayout.LayoutParams(dp(7), dp(7)));
            col.addView(titleRow);
            TextView d = Ui.tv(MainActivity.this, desc, 11.5f, Ui.MUTED, false);
            col.addView(d, lp(-1, -2, 0, 3, 0, 0));
            status = Ui.tv(MainActivity.this, "", 11.5f, Ui.MUTED, false);
            status.setMaxLines(2);
            col.addView(status, lp(-1, -2, 0, 3, 0, 0));
            root.addView(col, new LinearLayout.LayoutParams(0,
                    ViewGroup.LayoutParams.WRAP_CONTENT, 1f));

            TextView chev = Ui.tv(MainActivity.this, "›", 22, Ui.DIM, false);
            root.addView(chev);

            root.setOnClickListener(v -> {
                select(id);
                openChannel(id);
            });
            Ui.press(root);
        }

        void update(String text, int color, boolean ok) {
            status.setText(text);
            status.setTextColor(color);
            dot.setBackground(Ui.round(color, 4, MainActivity.this));
        }

        void setSelected(boolean on) {
            root.setBackground(Ui.roundStroke(on ? Ui.CARD_HI : Ui.CARD, Ui.RADIUS_CARD,
                    on ? Ui.ACCENT : Ui.HAIRLINE, on ? 1.5f : 1, MainActivity.this));
            glyph.setTint(on ? Ui.ACCENT : Ui.MUTED);
            titleView.setTextColor(on ? Ui.TEXT : Ui.MUTED);
        }
    }

    private void select(String id) {
        selected = id;
        prefs.setLastChannel(id);
        refreshSelection();
    }

    private void refreshSelection() {
        cardBt.setSelected("bt".equals(selected));
        if (cardUsb != null) cardUsb.setSelected("usb".equals(selected));
        cardAdb.setSelected("adb".equals(selected));
        cardNet.setSelected("net".equals(selected));
        cardIme.setSelected("ime".equals(selected));
        updateSegments();
        startBtn.setText("ime".equals(selected) ? "打开输入法设置"
                : "bt".equals(selected) && btBlocker() != null ? "蓝牙键盘设置" : "开始键盘输入");
        summaryTitle.setText(channelName(selected));
        summarySub.setText(channelHint(selected));
        if (summaryState != null) {
            summaryState.setText("当前选择");
            summaryState.setTextColor(Ui.ACCENT);
        }
    }

    private String channelName(String id) {
        switch (id) {
            case "bt": return "蓝牙 HID";
            case "usb": return "USB HID";
            case "adb": return "ADB 转发";
            case "net": return "局域网";
            case "ime": return "全屏输入法";
            default: return id;
        }
    }

    private String channelHint(String id) {
        switch (id) {
            case "bt": return "零 PC 端软件，Windows 将其识别为标准蓝牙键盘";
            case "usb": return "仅在 /dev/hidg0 可写时可用，否则请改用 ADB 或网络";
            case "adb": return "手机监听本地端口，PC 用 adb forward 连接接收器";
            case "net": return "手机与电脑同一局域网，接收器负责注入按键";
            case "ime": return "作为系统输入法，配合第三方远程桌面间接输入";
            default: return "";
        }
    }

    // ------------------------------------------------------------------ status

    private BtState btBlocker() {
        BluetoothManager manager = getSystemService(BluetoothManager.class);
        BluetoothAdapter adapter = manager == null ? null : manager.getAdapter();
        if (adapter == null) return BtState.NO_ADAPTER;
        if (!hasBtPermissions()) return BtState.PERMISSION;
        try {
            if (!adapter.isEnabled()) return BtState.OFF;
        } catch (SecurityException ignored) {
            return BtState.PERMISSION;
        }
        return prefs.btDisabled() ? BtState.STOPPED : null;
    }

    private void probeBluetooth() {
        int generation = ++btProbeGeneration;
        BtState blocked = btBlocker();
        if (blocked == BtState.STOPPED && !prefs.btOriginalName().isEmpty()) {
            BluetoothTransport.restoreAdapterName(this);
        }
        btState = blocked == null ? BtState.CHECKING : blocked;
        refresh();
        if (blocked != null) return;
        Capabilities.probeBluetoothHid(this, (ok, detail) -> runOnUiThread(() -> {
            if (generation != btProbeGeneration || isFinishing() || isDestroyed()) return;
            BtState current = btBlocker();
            btState = current != null ? current : ok ? BtState.READY : BtState.UNCONFIRMED;
            refresh();
        }));
    }

    private int btColor() {
        if (btState == BtState.READY) return Ui.GREEN;
        if (btState == BtState.STOPPED || btState == BtState.CHECKING) return Ui.MUTED;
        return Ui.AMBER;
    }

    private void refresh() {
        if (cardBt == null) return;
        String status = btState.label;
        switch (btState) {
            case OFF: status += " · 点击打开设置"; break;
            case STOPPED: status += " · 点击启用"; break;
            case PERMISSION: status += " · 点击设置"; break;
            case READY: status = "可用 · 点击配对/连接"; break;
            case UNCONFIRMED: status = "开始键盘时确认 HID 支持"; break;
        }
        cardBt.update(status, btColor(), btState == BtState.READY);
        if (updateBtSheet != null) updateBtSheet.run();

        Capabilities.Result usb = Capabilities.usbHidGadget();
        if (cardUsb != null) {
            cardUsb.update(usb.detail, usb.available ? Ui.GREEN : Ui.AMBER, usb.available);
        }

        cardAdb.update("端口 " + prefs.adbPort() + " · 等待 PC adb forward",
                Ui.ACCENT, true);

        String host = prefs.netHost();
        if (host.isEmpty()) {
            cardNet.update("未配置电脑地址 · 点击搜索/填写", Ui.AMBER, false);
        } else {
            cardNet.update(host + ":" + prefs.netPort(), Ui.ACCENT, true);
        }

        if (Capabilities.imeSelected(this)) {
            cardIme.update("当前已是默认输入法", Ui.GREEN, true);
        } else if (Capabilities.imeEnabled(this)) {
            cardIme.update("已启用，尚未设为默认输入法", Ui.AMBER, true);
        } else {
            cardIme.update("未启用 · 点击查看开启步骤", Ui.MUTED, false);
        }
        refreshSelection();
    }

    // ------------------------------------------------------------------ actions

    private void startSelected() {
        switch (selected) {
            case "bt":
                if (btBlocker() != null) {
                    openChannel("bt");
                    return;
                }
                launchKeyboard("bt");
                break;
            case "usb": {
                Capabilities.Result r = Capabilities.usbHidGadget();
                if (!r.available) {
                    unavailable("USB HID 不可用", r.detail, "ADB 转发", () -> {
                        select("adb");
                        showAdbDialog();
                    });
                    return;
                }
                launchKeyboard("usb");
                break;
            }
            case "adb":
                showAdbDialog();
                break;
            case "net":
                if (prefs.netHost().isEmpty()) showNetDialog();
                else launchKeyboard("net");
                break;
            case "ime":
                openImeSettings();
                break;
        }
    }

    private void launchKeyboard(String channel) {
        if ("bt".equals(channel) && btBlocker() != null) {
            showBtDialog();
            return;
        }
        Intent i = new Intent(this, KeyboardActivity.class);
        i.putExtra("channel", channel);
        try {
            startActivity(i);
        } catch (Throwable t) {
            CrashLog.log(this, t);
            new AlertDialog.Builder(this)
                    .setTitle("无法打开键盘")
                    .setMessage(android.util.Log.getStackTraceString(t))
                    .setPositiveButton("关闭", null)
                    .show();
        }
    }

    private void openChannel(String id) {
        switch (id) {
            case "bt":
                showBtDialog();
                break;
            case "usb": showUsbDialog(); break;
            case "adb": showAdbDialog(); break;
            case "net": showNetDialog(); break;
            case "ime": showImeDialog(); break;
        }
    }

    private void showBtDialog() {
        if (btBlocker() != null || btState == BtState.OFF || btState == BtState.STOPPED
                || btState == BtState.PERMISSION) probeBluetooth();
        LinearLayout content = Ui.col(this);
        ScrollView sv = new ScrollView(this);
        sv.addView(content);
        Dialog dialog = Ui.sheet(this, "蓝牙 HID 配对", sv);
        updateBtSheet = () -> renderBtSheet(dialog, content);
        dialog.setOnDismissListener(ignored -> updateBtSheet = null);
        updateBtSheet.run();
        dialog.show();
    }

    private void renderBtSheet(Dialog dialog, LinearLayout content) {
        content.removeAllViews();
        TextView chip = Ui.tv(this, btState.label, 13, btColor(), true);
        chip.setBackground(Ui.round(Ui.CARD_HI, 10, this));
        chip.setPadding(dp(12), dp(8), dp(12), dp(8));
        content.addView(chip);

        boolean canStart = btState == BtState.READY || btState == BtState.CHECKING
                || btState == BtState.UNCONFIRMED;
        if (canStart) {
            addDialogHeading(content, "首次配对", "Windows 无需安装接收器。");
            addDialogStep(content, "01", "点“开始键盘”，再点键盘顶部的 ⋯ →「配对」。");
            addDialogStep(content, "02", "允许手机被发现，在 Windows 上添加蓝牙设备 PCEK。");
            addDialogStep(content, "03", "键盘顶部变绿后即可输入。用完点 ⋯ →「停用键盘」。");
            TextView note = Ui.tv(this, "停用只断开 PCEK，保留系统蓝牙和配对记录。", 11.5f, Ui.MUTED, false);
            content.addView(note, lp(-1, -2, 0, 10, 0, 0));
            TextView pair = Ui.sheetButton(this, "配对选项", false, () -> {
                dialog.dismiss();
                if (btBlocker() == null) showBtPairMenu();
            });
            content.addView(pair, lp(-1, -2, 0, 12, 0, 0));
            TextView stop = Ui.sheetButton(this, "停用蓝牙键盘", false, () -> {
                BluetoothTransport.stopKeyboard(this);
                probeBluetooth();
            });
            stop.setTextColor(Ui.RED);
            content.addView(stop, lp(-1, -2, 0, 8, 0, 0));
        } else {
            String hint;
            switch (btState) {
                case OFF: hint = "请先在系统设置中打开蓝牙，再回到这里使用蓝牙键盘。"; break;
                case PERMISSION: hint = "请在应用权限中允许 PCEK 访问附近设备。"; break;
                case STOPPED: hint = "PCEK 不会自动连接电脑。系统蓝牙和已配对设备保持不变。"; break;
                default: hint = "可以改用局域网或 ADB 转发。";
            }
            TextView info = Ui.tv(this, hint, 13, Ui.MUTED, false);
            content.addView(info, lp(-1, -2, 0, 14, 0, 2));
        }
        LinearLayout actions = Ui.sheetActions(this);
        actions.addView(Ui.sheetButton(this, "关闭", false, dialog::dismiss));
        if (btState != BtState.NO_ADAPTER) {
            String label = canStart ? "开始键盘" : btState == BtState.STOPPED ? "启用蓝牙键盘"
                    : btState == BtState.PERMISSION ? "应用设置" : "蓝牙设置";
            actions.addView(Ui.sheetButton(this, label, true, () -> {
                if (btState == BtState.STOPPED) {
                    prefs.setBtDisabled(false);
                    probeBluetooth();
                } else if (btState == BtState.OFF || btState == BtState.PERMISSION) {
                    openBluetoothSettings();
                } else {
                    dialog.dismiss();
                    launchKeyboard("bt");
                }
            }), lp(-2, -2, 8, 0, 0, 0));
        }
        content.addView(actions);
    }

    private void openBluetoothSettings() {
        try {
            Intent settings = btState == BtState.PERMISSION
                    ? new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
                            android.net.Uri.parse("package:" + getPackageName()))
                    : new Intent(Settings.ACTION_BLUETOOTH_SETTINGS);
            startActivity(settings);
        } catch (android.content.ActivityNotFoundException | SecurityException e) {
            Toast.makeText(this, "请在手机系统设置中检查蓝牙和附近设备权限", Toast.LENGTH_LONG).show();
        }
    }

    private void showBtPairMenu() {
        LinearLayout body = Ui.col(this);
        TextView hint = Ui.tv(this,
                "推荐先开始键盘，再让 Windows 搜索，这样 Windows 才能看到已注册的 HID 服务。",
                11.5f, Ui.MUTED, false);
        hint.setLineSpacing(dp(3), 1f);
        body.addView(hint, lp(-1, -2, 0, 0, 0, 10));

        final Dialog d = Ui.sheet(this, "配对操作", body);
        addMenuOption(body, "让手机可被发现", "300 秒内可从 Windows 搜索到本机", () -> {
            d.dismiss();
            requestDiscoverable();
        });
        addMenuOption(body, "选择已配对的电脑", "只尝试连接一次，不会循环重连", () -> {
            d.dismiss();
            showBondedDevices();
        });
        addMenuOption(body, "开始键盘并注册 HID", "推荐：先注册，再从键盘顶部配对", () -> {
            d.dismiss();
            launchKeyboard("bt");
        });
        LinearLayout actions = Ui.sheetActions(this);
        actions.addView(Ui.sheetButton(this, "取消", false, d::dismiss));
        body.addView(actions);
        d.show();
    }

    private void addMenuOption(LinearLayout parent, String title, String desc, Runnable action) {
        LinearLayout row = Ui.col(this);
        row.setBackground(Ui.roundStroke(Ui.CARD_HI, 12, Ui.HAIRLINE, 1, this));
        row.setPadding(dp(14), dp(12), dp(14), dp(12));
        row.setClickable(true);
        TextView t = Ui.tv(this, title, 13.5f, Ui.TEXT, true);
        row.addView(t);
        TextView s = Ui.tv(this, desc, 11.5f, Ui.MUTED, false);
        row.addView(s, lp(-1, -2, 0, 2, 0, 0));
        row.setOnClickListener(v -> action.run());
        parent.addView(row, lp(-1, -2, 0, 0, 0, 8));
    }

    private void requestDiscoverable() {
        if (!hasBtPermissions()) {
            requestBtPermission();
            return;
        }
        if (!hasAdvertisePermission()) {
            requestPermissions(new String[]{Manifest.permission.BLUETOOTH_ADVERTISE}, 8);
            return;
        }
        if (btBlocker() != null) {
            showBtDialog();
            return;
        }
        BluetoothTransport.applyAdapterName(this);
        requestDiscoverableNow();
    }

    private void requestDiscoverableNow() {
        try {
            Intent i = new Intent(BluetoothAdapter.ACTION_REQUEST_DISCOVERABLE);
            i.putExtra(BluetoothAdapter.EXTRA_DISCOVERABLE_DURATION, 300);
            startActivity(i);
        } catch (Exception e) {
            Toast.makeText(this, "无法打开可发现模式，请到系统蓝牙设置中开启", Toast.LENGTH_LONG).show();
        }
    }

    private void showBondedDevices() {
        BluetoothManager bm = (BluetoothManager) getSystemService(Context.BLUETOOTH_SERVICE);
        BluetoothAdapter adapter = bm == null ? null : bm.getAdapter();
        if (adapter == null) return;
        List<String> names = new ArrayList<>();
        List<String> addrs = new ArrayList<>();
        try {
            Set<BluetoothDevice> set = adapter.getBondedDevices();
            for (BluetoothDevice d : set) {
                String n;
                try {
                    n = d.getName();
                } catch (Exception e) {
                    n = d.getAddress();
                }
                names.add(n + "\n" + d.getAddress());
                addrs.add(d.getAddress());
            }
        } catch (SecurityException e) {
            Toast.makeText(this, "缺少蓝牙权限", Toast.LENGTH_SHORT).show();
            return;
        }
        if (names.isEmpty()) {
            Toast.makeText(this, "没有已配对设备，请先在 Windows 上配对", Toast.LENGTH_LONG).show();
            return;
        }
        LinearLayout body = Ui.col(this);
        final Dialog d = Ui.sheet(this, "选择已配对的电脑", body);
        for (int i = 0; i < names.size(); i++) {
            final int which = i;
            String label = names.get(i).replace("\n", " · ");
            addMenuOption(body, label, "点击连接这台电脑", () -> {
                d.dismiss();
                prefs.setBtPendingAddress(addrs.get(which));
                prefs.setBtAddress(addrs.get(which));
                launchKeyboard("bt");
            });
        }
        LinearLayout actions = Ui.sheetActions(this);
        actions.addView(Ui.sheetButton(this, "取消", false, d::dismiss));
        body.addView(actions);
        d.show();
    }

    private void showUsbDialog() {
        Capabilities.Result r = Capabilities.usbHidGadget();
        new AlertDialog.Builder(this)
                .setTitle("USB HID（数据线直连）")
                .setMessage(r.detail + "\n\n"
                        + "技术前提：手机内核需暴露 /dev/hidg0 并允许本应用写入，通常只有 root 或厂商开放 USB gadget 的机型可用。\n\n"
                        + "绝大多数零售非 root 手机不支持该模式。若不可用，请改用 ADB 转发或网络通道，二者同样可通过数据线/局域网完成输入。")
                .setPositiveButton(r.available ? "开始键盘" : "改用 ADB", (d, w) -> {
                    if (r.available) launchKeyboard("usb");
                    else {
                        select("adb");
                        showAdbDialog();
                    }
                })
                .setNegativeButton("关闭", null)
                .show();
    }

    private void showAdbDialog() {
        final int port = 58400;
        final String cmd = "adb forward tcp:" + port + " tcp:" + port;

        LinearLayout content = Ui.col(this);
        TextView chip = Ui.mono(this, "127.0.0.1 : " + port, 12, Ui.INFO, true);
        chip.setBackground(Ui.round(Ui.CARD_HI, 10, this));
        chip.setPadding(dp(12), dp(8), dp(12), dp(8));
        content.addView(chip);

        addDialogHeading(content, "原理", "手机在本地监听，PC 接收器通过 adb forward 连接并注入按键。");
        addDialogStep(content, "01", "手机开启开发者选项 → USB 调试，并连接数据线。");
        addDialogStep(content, "02", "PC 运行接收器并切换到 USB/ADB，它会自动执行端口转发。");
        addDialogStep(content, "03", "手机点“开始键盘”；首次连接请在手机上允许 USB 调试。");

        TextView code = Ui.mono(this, cmd, 11, Ui.TEXT, false);
        code.setTextIsSelectable(true);
        code.setBackground(Ui.round(Ui.CARD_HI, 10, this));
        code.setPadding(dp(12), dp(10), dp(12), dp(10));
        content.addView(code, lp(-1, -2, 0, 12, 0, 0));

        addDialogHeading(content, "限制", "Windows 登录界面之前、BIOS/UEFI、部分全屏游戏和安全输入框内不可用。");
        TextView limit = Ui.tv(this, "Ctrl+Alt+Del 只能通过蓝牙 HID 发送；ADB 端口固定 58400，无需在手机端修改。",
                11.5f, Ui.DIM, false);
        limit.setLineSpacing(dp(3), 1f);
        content.addView(limit, lp(-1, -2, 0, 2, 0, 0));

        ScrollView sv = new ScrollView(this);
        sv.setFillViewport(false);
        sv.addView(content);
        sv.setLayoutParams(new LinearLayout.LayoutParams(-1, dp(380)));

        final Dialog d = Ui.sheet(this, "ADB 转发", sv);
        LinearLayout actions = Ui.sheetActions(this);
        actions.addView(Ui.sheetButton(this, "复制命令", false, () -> {
            ClipboardManager cm = (ClipboardManager) getSystemService(Context.CLIPBOARD_SERVICE);
            cm.setPrimaryClip(ClipData.newPlainText("adb", cmd));
            Toast.makeText(this, "已复制", Toast.LENGTH_SHORT).show();
        }));
        LinearLayout.LayoutParams gap = new LinearLayout.LayoutParams(-2, -2);
        gap.leftMargin = dp(8);
        TextView close = Ui.sheetButton(this, "关闭", false, d::dismiss);
        actions.addView(close, gap);
        TextView start = Ui.sheetButton(this, "开始键盘", true, () -> {
            d.dismiss();
            launchKeyboard("adb");
        });
        LinearLayout.LayoutParams gap2 = new LinearLayout.LayoutParams(-2, -2);
        gap2.leftMargin = dp(8);
        actions.addView(start, gap2);
        content.addView(actions);
        d.show();
    }

    private void addDialogHeading(LinearLayout parent, String title, String desc) {
        TextView h = Ui.tv(this, title, 12, Ui.ACCENT, true);
        h.setPadding(0, dp(14), 0, dp(3));
        parent.addView(h);
        TextView p = Ui.tv(this, desc, 12, Ui.MUTED, false);
        p.setLineSpacing(dp(3), 1f);
        parent.addView(p);
    }

    private void addDialogStep(LinearLayout parent, String num, String text) {
        LinearLayout row = Ui.row(this);
        row.setGravity(Gravity.TOP);
        TextView n = Ui.mono(this, num, 10.5f, Ui.ACCENT, true);
        n.setPadding(0, dp(3), dp(10), 0);
        row.addView(n);
        TextView t = Ui.tv(this, text, 12, Ui.TEXT, false);
        t.setLineSpacing(dp(3), 1f);
        row.addView(t, new LinearLayout.LayoutParams(0, -2, 1f));
        parent.addView(row, lp(-1, -2, 0, 8, 0, 0));
    }

    private void showNetDialog() {
        LinearLayout box = Ui.col(this);

        EditText host = field("电脑 IP，例如 192.168.1.10", prefs.netHost(), false);
        EditText port = field("端口", String.valueOf(prefs.netPort()), true);
        EditText token = field("配对令牌（与接收器窗口一致）", prefs.netToken(), false);
        box.addView(label("电脑地址"));
        box.addView(host);
        box.addView(label("端口"));
        box.addView(port);
        box.addView(label("配对令牌"));
        box.addView(token);
        TextView tokenHint = Ui.tv(this,
                "必须与接收器窗口显示的 6 位令牌一致，否则会被拒绝；不一致时 PC 会弹窗提示。",
                11f, Ui.DIM, false);
        tokenHint.setLineSpacing(dp(2), 1f);
        box.addView(tokenHint, lp(-1, -2, 0, 0, 0, 6));

        TextView found = Ui.tv(this, "正在搜索局域网接收器…", 11.5f, Ui.MUTED, false);
        box.addView(found, lp(-1, -2, 0, 8, 0, 6));

        final Dialog dlg = Ui.sheet(this, "局域网连接", box);
        LinearLayout actions = Ui.sheetActions(this);
        actions.addView(Ui.sheetButton(this, "取消", false, dlg::dismiss));
        LinearLayout.LayoutParams gap = new LinearLayout.LayoutParams(-2, -2);
        gap.leftMargin = dp(8);
        actions.addView(Ui.sheetButton(this, "保存并开始", true, () -> {
            dlg.dismiss();
            saveNet(host, port, token);
            launchKeyboard("net");
        }), gap);
        box.addView(actions);

        dlg.setOnDismissListener(x -> {
            if (discovery != null) {
                discovery.stop();
                discovery = null;
            }
        });
        dlg.show();
        discovery = new Discovery();
        discovery.start((name, ip, p, tokenRequired) -> runOnUiThread(() -> {
            found.setText("发现：" + name + "  " + ip + ":" + p
                    + (tokenRequired ? "（需要令牌）" : ""));
            found.setTextColor(Ui.GREEN);
            if (host.getText().toString().trim().isEmpty()) host.setText(ip);
            port.setText(String.valueOf(p));
        }));
    }

    private void saveNet(EditText host, EditText port, EditText token) {
        String h = host.getText().toString().trim();
        String t = token.getText().toString().trim();
        int p;
        try {
            p = Integer.parseInt(port.getText().toString().trim());
        } catch (Exception e) {
            p = 9090;
        }
        prefs.setNetHost(h);
        prefs.setNetPort(p);
        prefs.setNetToken(t);
        refresh();
    }

    private EditText field(String hint, String value, boolean number) {
        EditText e = new EditText(this);
        e.setHint(hint);
        e.setText(value);
        e.setTextSize(15);
        e.setTextColor(Ui.TEXT);
        e.setHintTextColor(Ui.DIM);
        e.setSingleLine(true);
        if (number) e.setInputType(InputType.TYPE_CLASS_NUMBER);
        e.setBackground(Ui.roundStroke(Ui.CARD, 10, Ui.HAIRLINE, 1, this));
        e.setPadding(dp(12), dp(10), dp(12), dp(10));
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(-1, -2);
        lp.bottomMargin = dp(10);
        e.setLayoutParams(lp);
        return e;
    }

    private TextView label(String s) {
        TextView t = Ui.tv(this, s, 11.5f, Ui.MUTED, false);
        t.setPadding(dp(2), dp(2), 0, dp(5));
        return t;
    }

    private void showImeDialog() {
        boolean selected = Capabilities.imeSelected(this);
        boolean enabled = Capabilities.imeEnabled(this);
        String state = selected ? "当前已是默认输入法"
                : enabled ? "已启用，但尚未设为默认输入法" : "尚未启用";

        LinearLayout content = Ui.col(this);
        TextView chip = Ui.mono(this, state, 11.5f,
                selected ? Ui.GREEN : Ui.AMBER, true);
        chip.setBackground(Ui.round(Ui.CARD_HI, 10, this));
        chip.setPadding(dp(12), dp(8), dp(12), dp(8));
        content.addView(chip);

        addDialogHeading(content, "启用步骤", "启用后，在任意文本框调出键盘即可使用横屏全屏键盘。");
        addDialogStep(content, "01", "点“打开输入法设置”，启用“PCEK（全屏）”。");
        addDialogStep(content, "02", "点“选择输入法”，把它设为当前输入法。");
        addDialogStep(content, "03", "在任意文本框调出键盘，即为 87/61 全屏键盘。");

        addDialogHeading(content, "适用场景", "配合Todesk/向日葵等远程控制工具，\n可把文字送进远程电脑。");
        TextView limit = Ui.tv(this,
                "限制：Ctrl/Alt/Win 组合键能否到达远程 PC，取决于远程工具是否透传 KeyEvent；部分工具只接收文本。本应用不记录、不上传按键内容。",
                11.5f, Ui.DIM, false);
        limit.setLineSpacing(dp(3), 1f);
        content.addView(limit, lp(-1, -2, 0, 6, 0, 0));

        ScrollView sv = new ScrollView(this);
        sv.addView(content);
        sv.setLayoutParams(new LinearLayout.LayoutParams(-1, dp(390)));

        final Dialog d = Ui.sheet(this, "全屏输入法（离线保底）", sv);
        LinearLayout actions = Ui.sheetActions(this);
        actions.addView(Ui.sheetButton(this, "关闭", false, d::dismiss));
        LinearLayout.LayoutParams gap = new LinearLayout.LayoutParams(-2, -2);
        gap.leftMargin = dp(8);
        actions.addView(Ui.sheetButton(this, "选择输入法", false, () -> {
            // Do not dismiss our dialog first: the system picker is a separate
            // window and is immediately closed when its owner dialog goes away.
            InputMethodManager imm = (InputMethodManager) getSystemService(Context.INPUT_METHOD_SERVICE);
            if (imm != null) imm.showInputMethodPicker();
        }), gap);
        LinearLayout.LayoutParams gap2 = new LinearLayout.LayoutParams(-2, -2);
        gap2.leftMargin = dp(8);
        actions.addView(Ui.sheetButton(this, "输入法设置", true, () -> {
            d.dismiss();
            openImeSettings();
        }), gap2);
        content.addView(actions);
        d.show();
    }

    private void openImeSettings() {
        try {
            startActivity(new Intent(Settings.ACTION_INPUT_METHOD_SETTINGS));
        } catch (Exception e) {
            Toast.makeText(this, "无法打开输入法设置", Toast.LENGTH_SHORT).show();
        }
    }

    private void unavailable(String title, String reason, String suggestion,
                             Runnable onSwitch) {
        new AlertDialog.Builder(this)
                .setTitle(title)
                .setMessage(reason + "\n\n建议改用：" + suggestion)
                .setPositiveButton("前往" + suggestion, (d, w) -> onSwitch.run())
                .setNegativeButton("关闭", null)
                .show();
    }

    private LinearLayout.LayoutParams lp(int w, int h, int l, int t, int r, int b) {
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(w, h);
        p.setMargins(dp(l), dp(t), dp(r), dp(b));
        return p;
    }

    private int dp(int v) {
        return Ui.dp(this, v);
    }
}
