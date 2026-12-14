package com.pckey.emergency;

import android.app.Activity;
import android.app.AlertDialog;
import android.app.Dialog;
import android.content.res.ColorStateList;
import android.os.Bundle;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.SeekBar;
import android.widget.TextView;

import com.pckey.emergency.view.ToggleView;

/** Settings page; every change is persisted immediately. */
public final class SettingsActivity extends Activity {

    private AppPrefs prefs;
    private TextView netHostRow, netPortRow, netTokenRow;

    private interface BoolGet { boolean get(); }
    private interface BoolSet { void set(boolean v); }

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        Ui.applyTheme(this);
        Ui.applySystemBarAppearance(getWindow());
        getWindow().setStatusBarColor(Ui.BG);
        getWindow().setNavigationBarColor(Ui.BG);
        prefs = AppPrefs.get(this);
        setContentView(build());
        Ui.applySystemBarAppearance(getWindow());
    }

    private View build() {
        ScrollView sv = new ScrollView(this);
        sv.setBackground(Ui.gradient(this));
        sv.setFillViewport(true);
        Ui.applySystemBarPadding(sv);
        LinearLayout root = Ui.col(this);
        root.setPadding(dp(20), dp(16), dp(20), dp(28));
        sv.addView(root);

        TextView back = Ui.tv(this, "‹  返回", 14, Ui.ACCENT, true);
        back.setPadding(0, dp(4), 0, dp(14));
        back.setOnClickListener(v -> finish());
        root.addView(back);

        root.addView(Ui.tv(this, "设置", 24, Ui.TEXT, true));
        root.addView(Ui.tv(this, "所有设置立即生效，下次启动沿用", 12, Ui.MUTED, false),
                lp(-1, -2, 0, 4, 0, 18));

        root.addView(section("外观"));
        addThemeSegment(root);
        TextView themeHint = Ui.tv(this, "白日模式为默认，取色自应用图标；黑夜模式适合暗光环境。",
                11, Ui.DIM, false);
        themeHint.setPadding(dp(6), 0, dp(6), dp(10));
        root.addView(themeHint);

        root.addView(section("键盘"));
        addSegment(root);
        addSwitch(root, "一次性修饰键", "点击 Ctrl/Shift/Alt/Win 后待触发，下一次按键自动组合", 
                prefs::oneShot, prefs::setOneShot);

        root.addView(section("反馈"));
        addSwitch(root, "触觉反馈", "按下按键时振动", prefs::haptics, prefs::setHaptics);
        addSeek(root, "振动强度", 1, 4, prefs.hapticStrength(), 1, value -> {
            prefs.setHapticStrength(value);
        }, v -> v <= 1 ? "轻" : v >= 4 ? "强" : "中");
        addSwitch(root, "按键音", "按下按键时播放系统按键音", prefs::sound, prefs::setSound);

        root.addView(section("显示与方向"));
        addSwitch(root, "屏幕常亮", "键盘界面保持亮屏，避免平放时熄屏", 
                prefs::keepScreenOn, prefs::setKeepScreenOn);
        addSwitch(root, "0°/180° 翻转", "键盘整体旋转 180°，便于手机侧边朝向显示器平放", 
                prefs::flip180, v -> {
                    prefs.setFlip180(v);
                });
        addSeek(root, "防误触边缘", 0, 24, prefs.edgeGuardDp(), 4, value -> {
            prefs.setEdgeGuardDp(value);
        }, v -> v == 0 ? "关闭" : v + " dp");

        root.addView(section("网络通道"));
        netHostRow = addValueRow(root, "电脑地址", prefs.netHost().isEmpty()
                ? "未设置" : prefs.netHost(), this::editHost);
        netPortRow = addValueRow(root, "端口", String.valueOf(prefs.netPort()),
                this::editPort);
        netTokenRow = addValueRow(root, "配对令牌", prefs.netToken().isEmpty()
                ? "未设置（不安全）" : "已设置", this::editToken);
        root.addView(hint("接收器窗口会显示 IP、端口和令牌；令牌用于阻止同一局域网内的未授权设备。"));
        root.addView(hint("ADB 转发端口固定 58400（PC 接收器内置），手机端无需设置。"));

        root.addView(section("应急操作"));
        addValueRow(root, "一键释放所有按键", "键盘右上角工具栏中的“释放”按钮；用于 PC 卡键", null);
        addValueRow(root, "返回连接管理", "键盘工具栏中的“退出”，或系统返回手势", null);

        root.addView(section("关于"));
        addValueRow(root, "版本", Ui.VERSION + " (" + Ui.VERSION_CODE + ")", null);
        addValueRow(root, "最近一次崩溃", CrashLog.last(this).isEmpty() ? "无记录" : "查看 / 清除",
                this::showCrashLog);
        addValueRow(root, "权限说明", "蓝牙（HID 注册）、网络（局域网）、振动。无存储、无通讯录、无位置权限。", null);
        addValueRow(root, "隐私", "不记录、不上传任何按键内容；配对令牌仅保存在本机。", null);
        addValueRow(root, "开源许可", "本应用未使用第三方运行库；Android 系统 API 版权归 Google。", null);

        root.addView(Ui.byLink(this), lp(-1, -2, 0, 22, 0, 0));
        TextView foot = Ui.tv(this, "PCEK · v" + Ui.VERSION, 10.5f, Ui.DIM, false);
        foot.setGravity(Gravity.CENTER);
        root.addView(foot, lp(-1, -2, 0, 8, 0, 0));
        return sv;
    }

    private TextView section(String s) {
        TextView t = Ui.tv(this, s, 13, Ui.TEXT, true);
        t.setLetterSpacing(0);
        t.setPadding(dp(4), dp(16), 0, dp(10));
        return t;
    }

    private TextView hint(String s) {
        TextView t = Ui.tv(this, s, 11, Ui.DIM, false);
        t.setPadding(dp(6), dp(2), dp(6), dp(6));
        return t;
    }

    @Override
    protected void onResume() {
        super.onResume();
        Ui.applySystemBarAppearance(getWindow());
        getWindow().setStatusBarColor(Ui.BG);
        getWindow().setNavigationBarColor(Ui.BG);
    }

    private void addThemeSegment(LinearLayout root) {
        LinearLayout row = Ui.row(this);
        row.setBackground(Ui.roundStroke(Ui.CARD, Ui.RADIUS_CARD, Ui.HAIRLINE, 1, this));
        row.setPadding(dp(4), dp(4), dp(4), dp(4));
        TextView day = seg("白日模式", !prefs.darkTheme());
        TextView night = seg("黑夜模式", prefs.darkTheme());
        day.setOnClickListener(v -> {
            prefs.setDarkTheme(false);
            recreate();
        });
        night.setOnClickListener(v -> {
            prefs.setDarkTheme(true);
            recreate();
        });
        row.addView(day, new LinearLayout.LayoutParams(0, dp(48), 1f));
        row.addView(night, new LinearLayout.LayoutParams(0, dp(48), 1f));
        root.addView(row, lp(-1, -2, 0, 0, 0, 8));
    }

    private void addSegment(LinearLayout root) {
        LinearLayout row = Ui.row(this);
        row.setBackground(Ui.roundStroke(Ui.CARD, Ui.RADIUS_CARD, Ui.HAIRLINE, 1, this));
        row.setPadding(dp(4), dp(4), dp(4), dp(4));
        TextView a = seg("87 键 TKL", prefs.layout87());
        TextView b = seg("61 键 60%", !prefs.layout87());
        a.setOnClickListener(v -> {
            prefs.setLayout87(true);
            refreshSeg(a, b, true);
        });
        b.setOnClickListener(v -> {
            prefs.setLayout87(false);
            refreshSeg(a, b, false);
        });
        row.addView(a, new LinearLayout.LayoutParams(0, dp(48), 1f));
        row.addView(b, new LinearLayout.LayoutParams(0, dp(48), 1f));
        root.addView(row, lp(-1, -2, 0, 0, 0, 8));
    }

    private TextView seg(String s, boolean on) {
        TextView t = Ui.tv(this, s, 13, on ? Ui.ACCENT_DARK : Ui.MUTED, true);
        t.setGravity(Gravity.CENTER);
        t.setBackground(on ? Ui.round(Ui.ACCENT, 22, this) : null);
        return t;
    }

    private void refreshSeg(TextView a, TextView b, boolean is87) {
        a.setTextColor(is87 ? Ui.ACCENT_DARK : Ui.MUTED);
        a.setBackground(is87 ? Ui.round(Ui.ACCENT, 22, this) : null);
        b.setTextColor(!is87 ? Ui.ACCENT_DARK : Ui.MUTED);
        b.setBackground(!is87 ? Ui.round(Ui.ACCENT, 22, this) : null);
    }

    private void addSwitch(LinearLayout root, String title, String sub,
                           BoolGet get, BoolSet set) {
        LinearLayout row = Ui.row(this);
        row.setBackground(Ui.roundStroke(Ui.CARD, Ui.RADIUS_CARD, Ui.HAIRLINE, 1, this));
        row.setPadding(dp(18), dp(16), dp(18), dp(16));
        LinearLayout col = Ui.col(this);
        col.addView(Ui.tv(this, title, 14.5f, Ui.TEXT, false));
        if (sub != null) col.addView(Ui.tv(this, sub, 11, Ui.MUTED, false),
                lp(-1, -2, 0, 2, 0, 0));
        row.addView(col, new LinearLayout.LayoutParams(0,
                ViewGroup.LayoutParams.WRAP_CONTENT, 1f));
        ToggleView sw = new ToggleView(this);
        sw.setChecked(get.get());
        sw.setOnCheckedChangeListener(set::set);
        row.addView(sw);
        root.addView(row, lp(-1, -2, 0, 0, 0, 8));
    }

    interface IntCallback { void on(int value); }
    interface IntLabel { String label(int value); }

    private void addSeek(LinearLayout root, String title, int min, int max, int value,
                         int step, IntCallback cb, IntLabel label) {
        LinearLayout box = Ui.col(this);
        box.setBackground(Ui.round(Ui.CARD, 12, this));
        box.setPadding(dp(14), dp(11), dp(14), dp(8));
        LinearLayout head = Ui.row(this);
        head.addView(Ui.tv(this, title, 14.5f, Ui.TEXT, false),
                new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f));
        TextView val = Ui.tv(this, label.label(value), 12, Ui.ACCENT, true);
        head.addView(val);
        box.addView(head);
        SeekBar bar = new SeekBar(this);
        bar.setProgressTintList(ColorStateList.valueOf(Ui.ACCENT));
        bar.setThumbTintList(ColorStateList.valueOf(Ui.ACCENT));
        bar.setProgressBackgroundTintList(ColorStateList.valueOf(Ui.HAIRLINE));
        int steps = Math.max(1, (max - min) / Math.max(1, step));
        bar.setMax(steps);
        bar.setProgress(Math.max(0, Math.min(steps, (value - min) / Math.max(1, step))));
        bar.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener() {
            @Override
            public void onProgressChanged(SeekBar seekBar, int progress, boolean fromUser) {
                int v = min + progress * step;
                val.setText(label.label(v));
                if (fromUser) cb.on(v);
            }

            @Override public void onStartTrackingTouch(SeekBar seekBar) {}
            @Override public void onStopTrackingTouch(SeekBar seekBar) {}
        });
        box.addView(bar, lp(-1, dp(36), 0, 0, 0, 0));
        root.addView(box, lp(-1, -2, 0, 0, 0, 8));
    }

    private TextView addValueRow(LinearLayout root, String title, String value, Runnable onClick) {
        LinearLayout row = Ui.row(this);
        row.setBackground(Ui.round(Ui.CARD, 18, this));
        row.setPadding(dp(18), dp(16), dp(18), dp(16));
        row.addView(Ui.tv(this, title, 14.5f, Ui.TEXT, false),
                new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f));
        TextView v = Ui.tv(this, value, 12, Ui.MUTED, false);
        v.setGravity(Gravity.END);
        v.setMaxWidth(dp(190));
        row.addView(v);
        if (onClick != null) {
            row.setClickable(true);
            row.setOnClickListener(x -> onClick.run());
            TextView chev = Ui.tv(this, "  ›", 16, Ui.DIM, false);
            row.addView(chev);
        }
        root.addView(row, lp(-1, -2, 0, 0, 0, 8));
        return v;
    }

    private void showCrashLog() {
        String text = CrashLog.last(this);
        if (text.isEmpty()) {
            android.widget.Toast.makeText(this, "没有崩溃记录", android.widget.Toast.LENGTH_SHORT).show();
            return;
        }
        new AlertDialog.Builder(this)
                .setTitle("最近一次崩溃")
                .setMessage(text)
                .setPositiveButton("关闭", null)
                .setNegativeButton("清除", (d, w) -> CrashLog.clear(this))
                .show();
    }

    private void editHost() {        editText("电脑地址", "例如 192.168.1.10", prefs.netHost(), false, s -> {
            prefs.setNetHost(s);
            netHostRow.setText(s.isEmpty() ? "未设置" : s);
        });
    }

    private void editPort() {
        editNumber("网络端口", prefs.netPort(), v -> {
            prefs.setNetPort(v);
            netPortRow.setText(String.valueOf(v));
        });
    }

    private void editToken() {
        editText("配对令牌", "与接收器窗口显示的令牌一致", prefs.netToken(), false, s -> {
            prefs.setNetToken(s);
            netTokenRow.setText(s.isEmpty() ? "未设置（不安全）" : "已设置");
        });
    }

    private void editNumber(String title, int value, IntCallback cb) {
        EditText e = dialogField(String.valueOf(value), true);
        e.setSelectAllOnFocus(true);
        LinearLayout body = Ui.col(this);
        body.addView(e);
        Dialog d = Ui.sheet(this, title, body);
        LinearLayout actions = Ui.sheetActions(this);
        actions.addView(Ui.sheetButton(this, "取消", false, d::dismiss));
        LinearLayout.LayoutParams gap = new LinearLayout.LayoutParams(-2, -2);
        gap.leftMargin = dp(8);
        actions.addView(Ui.sheetButton(this, "保存", true, () -> {
            try {
                int v = Integer.parseInt(e.getText().toString().trim());
                if (v > 0 && v < 65536) {
                    d.dismiss();
                    cb.on(v);
                    return;
                }
            } catch (Exception ignored) {
            }
            android.widget.Toast.makeText(this, "请输入 1–65535 的端口", android.widget.Toast.LENGTH_SHORT).show();
        }), gap);
        body.addView(actions);
        d.show();
    }

    private void editText(String title, String hint, String value, boolean numeric,
                          java.util.function.Consumer<String> cb) {
        EditText e = dialogField(value, numeric);
        e.setHint(hint);
        LinearLayout body = Ui.col(this);
        body.addView(e);
        Dialog d = Ui.sheet(this, title, body);
        LinearLayout actions = Ui.sheetActions(this);
        actions.addView(Ui.sheetButton(this, "取消", false, d::dismiss));
        LinearLayout.LayoutParams gap = new LinearLayout.LayoutParams(-2, -2);
        gap.leftMargin = dp(8);
        actions.addView(Ui.sheetButton(this, "保存", true, () -> {
            d.dismiss();
            cb.accept(e.getText().toString().trim());
        }), gap);
        body.addView(actions);
        d.show();
    }

    private EditText dialogField(String value, boolean numeric) {
        EditText e = new EditText(this);
        e.setText(value);
        e.setSingleLine(true);
        e.setTextSize(15);
        e.setTextColor(Ui.TEXT);
        e.setHintTextColor(Ui.DIM);
        if (numeric) e.setInputType(InputType.TYPE_CLASS_NUMBER);
        e.setBackground(Ui.roundStroke(Ui.CARD, 10, Ui.HAIRLINE, 1, this));
        e.setPadding(dp(14), dp(11), dp(14), dp(11));
        e.setLayoutParams(new LinearLayout.LayoutParams(-1, -2));
        return e;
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
