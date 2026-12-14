package com.pckey.emergency.ime;

import android.content.Intent;
import android.inputmethodservice.InputMethodService;
import android.os.Build;
import android.os.SystemClock;
import android.text.TextUtils;
import android.view.Gravity;
import android.view.KeyEvent;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowInsets;
import android.view.WindowManager;
import android.view.inputmethod.EditorInfo;
import android.view.inputmethod.InputConnection;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;

import com.pckey.emergency.AppPrefs;
import com.pckey.emergency.MainActivity;
import com.pckey.emergency.Ui;
import com.pckey.emergency.core.HidUsage;
import com.pckey.emergency.core.KeyEngine;
import com.pckey.emergency.view.KeyboardView;

/**
 * Full-screen IME fallback. Returns the same 87/61 keyboard view and sends text
 * through InputConnection, or KeyEvent for special keys and combinations.
 */
public final class KeyboardIme extends InputMethodService {

    private AppPrefs prefs;
    private KeyboardView keyboard;
    private KeyEngine engine;
    private TextView preview;
    private TextView layoutBtn;
    private TextView symbolBtn;
    private TextView hint;
    private FrameLayout keyboardWrap;
    private LinearLayout imeBar;
    private TextView imeHandle;
    private boolean previewVisible = true;
    private final boolean[] sent = new boolean[256];

    @Override
    public void onCreate() {
        super.onCreate();
        prefs = AppPrefs.get(this);
    }

    @Override
    public View onCreateInputView() {
        Ui.applyTheme(this);
        LinearLayout root = Ui.col(this);
        root.setBackgroundColor(Ui.BG);

        LinearLayout bar = Ui.row(this);
        imeBar = bar;
        bar.setBackgroundColor(Ui.CARD);
        bar.setPadding(dp(12), dp(5), dp(8), dp(5));
        TextView title = Ui.tv(this, "PCEK", 13, Ui.TEXT, true);
        bar.addView(title, new LinearLayout.LayoutParams(0,
                ViewGroup.LayoutParams.WRAP_CONTENT, 1f));

        layoutBtn = tool(prefs.layout87() ? "87 键" : "61 键", v -> {
            engine.releaseAll();
            boolean is87 = !prefs.layout87();
            prefs.setLayout87(is87);
            keyboard.setLayout87(is87);
            layoutBtn.setText(is87 ? "87 键" : "61 键");
        });
        bar.addView(layoutBtn);
        symbolBtn = tool("符号", v -> {
            engine.setSymbolLayer(!engine.isSymbolLayer());
            updateSymbolButton();
        });
        bar.addView(symbolBtn);
        bar.addView(tool("预览", v -> {
            previewVisible = !previewVisible;
            preview.setVisibility(previewVisible ? View.VISIBLE : View.GONE);
        }));
        bar.addView(tool("翻转", v -> {
            prefs.setFlip180(!prefs.flip180());
            applyFlip();
        }));
        bar.addView(tool("收起", v -> setChromeVisible(false)));
        bar.addView(tool("退出", v -> {
            Intent i = new Intent(this, MainActivity.class);
            i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            startActivity(i);
            requestHideSelf(0);
        }));
        root.addView(bar, new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, dp(38)));

        preview = Ui.tv(this, "输入预览", 12, Ui.MUTED, false);
        preview.setSingleLine(true);
        preview.setEllipsize(TextUtils.TruncateAt.START);
        preview.setPadding(dp(12), dp(8), dp(12), dp(8));
        preview.setBackgroundColor(Ui.CARD_HI);
        root.addView(preview, new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, dp(34)));

        FrameLayout wrap = new FrameLayout(this);
        keyboardWrap = wrap;
        keyboard = new KeyboardView(this);
        keyboard.setLayout87(prefs.layout87());
        keyboard.setEdgeGuardDp(prefs.edgeGuardDp());
        engine = new KeyEngine(new ImeOutput());
        engine.setOneShotEnabled(prefs.oneShot());
        keyboard.setEngine(engine);
        updateSymbolButton();
        wrap.addView(keyboard, new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));

        hint = Ui.tv(this, "请将手机横屏使用（本输入法为全屏硬件键盘）", 13, Ui.AMBER, true);
        hint.setGravity(Gravity.CENTER);
        hint.setBackgroundColor(Ui.CARD);
        hint.setPadding(dp(10), dp(10), dp(10), dp(10));
        FrameLayout.LayoutParams hLp = new FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT,
                Gravity.CENTER);
        wrap.addView(hint, hLp);

        imeHandle = Ui.tv(this, "⋯", 13, Ui.MUTED, true);
        imeHandle.setGravity(Gravity.CENTER);
        imeHandle.setBackground(Ui.round(Ui.CARD, 9, this));
        imeHandle.setClickable(true);
        imeHandle.setOnClickListener(v -> setChromeVisible(true));
        FrameLayout.LayoutParams handleLp = new FrameLayout.LayoutParams(
                dp(52), dp(18), Gravity.TOP | Gravity.CENTER_HORIZONTAL);
        handleLp.topMargin = dp(2);
        wrap.addView(imeHandle, handleLp);
        imeHandle.setVisibility(View.GONE);

        root.addView(wrap, new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, 0, 1f));

        root.setOnApplyWindowInsetsListener((v, insets) -> {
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
            }
            v.setPadding(l, t, r, b);
            return insets;
        });

        if (prefs.keepScreenOn()) {
            getWindow().getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        }
        applyFlip();
        updateOrientationHint();
        return root;
    }

    private void applyFlip() {
        if (keyboardWrap != null) {
            keyboardWrap.setRotation(prefs.flip180() ? 180f : 0f);
        }
    }

    private void updateSymbolButton() {
        if (symbolBtn == null) return;
        boolean on = engine != null && engine.isSymbolLayer();
        symbolBtn.setTextColor(on ? Ui.ACCENT_DARK : Ui.TEXT);
        symbolBtn.setBackground(Ui.round(on ? Ui.ACCENT : Ui.CARD_HI, 8, this));
    }

    private void setChromeVisible(boolean visible) {
        if (imeBar == null) return;
        imeBar.setVisibility(visible ? View.VISIBLE : View.GONE);
        if (preview != null) {
            preview.setVisibility(visible && previewVisible ? View.VISIBLE : View.GONE);
        }
        if (imeHandle != null) {
            imeHandle.setVisibility(visible ? View.GONE : View.VISIBLE);
        }
    }

    private TextView tool(String label, View.OnClickListener l) {
        TextView t = Ui.tv(this, label, 12, Ui.TEXT, true);
        t.setGravity(Gravity.CENTER);
        t.setPadding(dp(10), dp(6), dp(10), dp(6));
        t.setBackground(Ui.round(Ui.CARD_HI, 8, this));
        t.setOnClickListener(l);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        lp.leftMargin = dp(6);
        t.setLayoutParams(lp);
        return t;
    }

    @Override
    public void onStartInputView(EditorInfo info, boolean restarting) {
        super.onStartInputView(info, restarting);
        updateOrientationHint();
        updatePreview();
    }

    @Override
    public void onUpdateSelection(int oldSelStart, int oldSelEnd, int newSelStart,
                                  int newSelEnd, int candidatesStart, int candidatesEnd) {
        super.onUpdateSelection(oldSelStart, oldSelEnd, newSelStart, newSelEnd,
                candidatesStart, candidatesEnd);
        updatePreview();
    }

    @Override
    public void onFinishInputView(boolean finishingInput) {
        if (engine != null) engine.releaseAll();
        super.onFinishInputView(finishingInput);
    }

    @Override
    public void onConfigurationChanged(android.content.res.Configuration newConfig) {
        super.onConfigurationChanged(newConfig);
        updateOrientationHint();
    }

    /** Full-screen by design: the keyboard is the entire IME surface. */
    @Override
    public boolean onEvaluateFullscreenMode() {
        return true;
    }

    @Override
    public boolean onEvaluateInputViewShown() {
        return true;
    }

    private void updateOrientationHint() {
        if (hint == null) return;
        boolean landscape = getResources().getConfiguration().orientation
                == android.content.res.Configuration.ORIENTATION_LANDSCAPE;
        hint.setVisibility(landscape ? View.GONE : View.VISIBLE);
    }

    private void updatePreview() {
        if (preview == null) return;
        InputConnection ic = getCurrentInputConnection();
        if (ic == null) {
            preview.setText("输入预览");
            return;
        }
        CharSequence before = ic.getTextBeforeCursor(80, 0);
        CharSequence after = ic.getTextAfterCursor(30, 0);
        String s = (before == null ? "" : before.toString()) + "｜"
                + (after == null ? "" : after.toString());
        preview.setText(s);
    }

    private void updatePreviewSafe() {
        try {
            updatePreview();
        } catch (Exception ignored) {
        }
    }

    private int dp(int v) {
        return Ui.dp(this, v);
    }

    // ------------------------------------------------------------------ output

    private final class ImeOutput implements KeyEngine.Output {
        @Override
        public void state(int mods, int[] usages) {
            // Not needed for InputConnection; semantic key() events follow.
        }

        @Override
        public void key(int usage, boolean down, int mods) {
            InputConnection ic = getCurrentInputConnection();
            if (ic == null) return;
            boolean ctrl = (mods & (HidUsage.MOD_LCTRL | HidUsage.MOD_RCTRL)) != 0;
            boolean alt = (mods & (HidUsage.MOD_LALT | HidUsage.MOD_RALT)) != 0;
            boolean gui = (mods & (HidUsage.MOD_LGUI | HidUsage.MOD_RGUI)) != 0;
            boolean shift = (mods & (HidUsage.MOD_LSHIFT | HidUsage.MOD_RSHIFT)) != 0;
            char c = HidUsage.charFor(usage, shift);

            if (!down) {
                if (c != 0 && !ctrl && !alt && !gui) return;
                if (!sent[usage]) return;
                sent[usage] = false;
                int code = keyCodeFor(usage);
                if (code != 0) {
                    long now = SystemClock.uptimeMillis();
                    ic.sendKeyEvent(new KeyEvent(now, now, KeyEvent.ACTION_UP, code, 0,
                            metaFor(mods)));
                }
                return;
            }

            if (c != 0 && !ctrl && !alt && !gui) {
                ic.commitText(String.valueOf(c), 1);
                updatePreviewSafe();
                return;
            }

            int code = keyCodeFor(usage);
            if (code == 0) return;
            long now = SystemClock.uptimeMillis();
            ic.sendKeyEvent(new KeyEvent(now, now, KeyEvent.ACTION_DOWN, code, 0,
                    metaFor(mods)));
            sent[usage] = true;
            updatePreviewSafe();
        }

        @Override
        public void releaseAll() {
            for (int i = 0; i < sent.length; i++) sent[i] = false;
        }
    }

    private static int metaFor(int mods) {
        int m = 0;
        if ((mods & (HidUsage.MOD_LSHIFT | HidUsage.MOD_RSHIFT)) != 0) m |= KeyEvent.META_SHIFT_ON;
        if ((mods & (HidUsage.MOD_LCTRL | HidUsage.MOD_RCTRL)) != 0) m |= KeyEvent.META_CTRL_ON;
        if ((mods & (HidUsage.MOD_LALT | HidUsage.MOD_RALT)) != 0) m |= KeyEvent.META_ALT_ON;
        if ((mods & (HidUsage.MOD_LGUI | HidUsage.MOD_RGUI)) != 0) m |= KeyEvent.META_META_ON;
        if ((mods & HidUsage.MOD_LSHIFT) != 0) m |= KeyEvent.META_SHIFT_LEFT_ON;
        if ((mods & HidUsage.MOD_RSHIFT) != 0) m |= KeyEvent.META_SHIFT_RIGHT_ON;
        if ((mods & HidUsage.MOD_LCTRL) != 0) m |= KeyEvent.META_CTRL_LEFT_ON;
        if ((mods & HidUsage.MOD_RCTRL) != 0) m |= KeyEvent.META_CTRL_RIGHT_ON;
        if ((mods & HidUsage.MOD_LALT) != 0) m |= KeyEvent.META_ALT_LEFT_ON;
        if ((mods & HidUsage.MOD_RALT) != 0) m |= KeyEvent.META_ALT_RIGHT_ON;
        if ((mods & HidUsage.MOD_LGUI) != 0) m |= KeyEvent.META_META_LEFT_ON;
        if ((mods & HidUsage.MOD_RGUI) != 0) m |= KeyEvent.META_META_RIGHT_ON;
        return m;
    }

    private static int keyCodeFor(int usage) {
        if (usage >= HidUsage.A && usage <= HidUsage.Z) {
            return KeyEvent.KEYCODE_A + (usage - HidUsage.A);
        }
        if (usage >= HidUsage.NUM_1 && usage <= HidUsage.NUM_0) {
            int d = usage - HidUsage.NUM_1 + 1;
            if (d == 10) d = 0;
            return KeyEvent.KEYCODE_0 + d;
        }
        switch (usage) {
            case HidUsage.ENTER: return KeyEvent.KEYCODE_ENTER;
            case HidUsage.ESC: return KeyEvent.KEYCODE_ESCAPE;
            case HidUsage.BACKSPACE: return KeyEvent.KEYCODE_DEL;
            case HidUsage.TAB: return KeyEvent.KEYCODE_TAB;
            case HidUsage.SPACE: return KeyEvent.KEYCODE_SPACE;
            case HidUsage.MINUS: return KeyEvent.KEYCODE_MINUS;
            case HidUsage.EQUALS: return KeyEvent.KEYCODE_EQUALS;
            case HidUsage.LEFT_BRACKET: return KeyEvent.KEYCODE_LEFT_BRACKET;
            case HidUsage.RIGHT_BRACKET: return KeyEvent.KEYCODE_RIGHT_BRACKET;
            case HidUsage.BACKSLASH: return KeyEvent.KEYCODE_BACKSLASH;
            case HidUsage.SEMICOLON: return KeyEvent.KEYCODE_SEMICOLON;
            case HidUsage.APOSTROPHE: return KeyEvent.KEYCODE_APOSTROPHE;
            case HidUsage.GRAVE: return KeyEvent.KEYCODE_GRAVE;
            case HidUsage.COMMA: return KeyEvent.KEYCODE_COMMA;
            case HidUsage.PERIOD: return KeyEvent.KEYCODE_PERIOD;
            case HidUsage.SLASH: return KeyEvent.KEYCODE_SLASH;
            case HidUsage.CAPS_LOCK: return KeyEvent.KEYCODE_CAPS_LOCK;
            case HidUsage.F1: return KeyEvent.KEYCODE_F1;
            case HidUsage.F2: return KeyEvent.KEYCODE_F2;
            case HidUsage.F3: return KeyEvent.KEYCODE_F3;
            case HidUsage.F4: return KeyEvent.KEYCODE_F4;
            case HidUsage.F5: return KeyEvent.KEYCODE_F5;
            case HidUsage.F6: return KeyEvent.KEYCODE_F6;
            case HidUsage.F7: return KeyEvent.KEYCODE_F7;
            case HidUsage.F8: return KeyEvent.KEYCODE_F8;
            case HidUsage.F9: return KeyEvent.KEYCODE_F9;
            case HidUsage.F10: return KeyEvent.KEYCODE_F10;
            case HidUsage.F11: return KeyEvent.KEYCODE_F11;
            case HidUsage.F12: return KeyEvent.KEYCODE_F12;
            case HidUsage.PRINT_SCREEN: return KeyEvent.KEYCODE_SYSRQ;
            case HidUsage.SCROLL_LOCK: return KeyEvent.KEYCODE_SCROLL_LOCK;
            case HidUsage.PAUSE: return KeyEvent.KEYCODE_BREAK;
            case HidUsage.INSERT: return KeyEvent.KEYCODE_INSERT;
            case HidUsage.HOME: return KeyEvent.KEYCODE_MOVE_HOME;
            case HidUsage.PAGE_UP: return KeyEvent.KEYCODE_PAGE_UP;
            case HidUsage.DELETE: return KeyEvent.KEYCODE_FORWARD_DEL;
            case HidUsage.END: return KeyEvent.KEYCODE_MOVE_END;
            case HidUsage.PAGE_DOWN: return KeyEvent.KEYCODE_PAGE_DOWN;
            case HidUsage.RIGHT: return KeyEvent.KEYCODE_DPAD_RIGHT;
            case HidUsage.LEFT: return KeyEvent.KEYCODE_DPAD_LEFT;
            case HidUsage.DOWN: return KeyEvent.KEYCODE_DPAD_DOWN;
            case HidUsage.UP: return KeyEvent.KEYCODE_DPAD_UP;
            case HidUsage.MENU: return KeyEvent.KEYCODE_MENU;
            case HidUsage.LEFT_CTRL: return KeyEvent.KEYCODE_CTRL_LEFT;
            case HidUsage.LEFT_SHIFT: return KeyEvent.KEYCODE_SHIFT_LEFT;
            case HidUsage.LEFT_ALT: return KeyEvent.KEYCODE_ALT_LEFT;
            case HidUsage.LEFT_GUI: return KeyEvent.KEYCODE_META_LEFT;
            case HidUsage.RIGHT_CTRL: return KeyEvent.KEYCODE_CTRL_RIGHT;
            case HidUsage.RIGHT_SHIFT: return KeyEvent.KEYCODE_SHIFT_RIGHT;
            case HidUsage.RIGHT_ALT: return KeyEvent.KEYCODE_ALT_RIGHT;
            case HidUsage.RIGHT_GUI: return KeyEvent.KEYCODE_META_RIGHT;
            default: return 0;
        }
    }
}
