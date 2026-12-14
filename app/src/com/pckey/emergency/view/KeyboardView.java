package com.pckey.emergency.view;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.media.AudioManager;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.util.SparseArray;
import android.view.MotionEvent;
import android.view.View;

import com.pckey.emergency.AppPrefs;
import com.pckey.emergency.Ui;
import com.pckey.emergency.core.HidUsage;
import com.pckey.emergency.core.KeyDef;
import com.pckey.emergency.core.KeyEngine;
import com.pckey.emergency.core.Layouts;

import java.util.ArrayList;
import java.util.List;

/** Full-screen, multi-touch keyboard surface. Draws and hit-tests every key itself. */
public final class KeyboardView extends View {

    private int C_BG;
    private int C_KEY;
    private int C_MOD;
    private int C_ALT;
    private int C_DOWN;
    private int C_TEXT;
    private int C_TEXT_DOWN;
    private int C_FN;
    private int C_FN_DIM;
    private int C_SYM;
    private int C_EDGE;
    private int C_SHADOW;
    private int C_SECOND;

    private final Paint fill = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint stroke = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint text = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Typeface labelFace = Typeface.create("sans-serif-medium", Typeface.NORMAL);
    private final Typeface monoFace = Typeface.create("monospace", Typeface.NORMAL);

    private final List<Box> boxes = new ArrayList<>(96);
    private final SparseArray<Press> presses = new SparseArray<>();

    private Layouts.Layout layout;
    private KeyEngine engine;
    private AppPrefs prefs;
    private Vibrator vibrator;
    private AudioManager audio;

    private float density;
    private float scaledDensity;
    private float insL, insT, insR, insB;
    private int edgeGuardPx;
    private int leftGuardPx, rightGuardPx;

    public KeyboardView(Context context) {
        super(context);
        density = getResources().getDisplayMetrics().density;
        scaledDensity = getResources().getDisplayMetrics().scaledDensity;
        prefs = AppPrefs.get(context);
        applyTheme();
        vibrator = (Vibrator) context.getSystemService(Context.VIBRATOR_SERVICE);
        audio = (AudioManager) context.getSystemService(Context.AUDIO_SERVICE);
        fill.setStyle(Paint.Style.FILL);
        stroke.setStyle(Paint.Style.STROKE);
        text.setTextAlign(Paint.Align.CENTER);
        setFocusable(true);
        setClickable(true);
        setContentDescription("全屏虚拟键盘");
    }

    public void setLayout87(boolean is87) {
        layout = Layouts.build(is87);
        presses.clear();
        rebuild();
        invalidate();
    }

    private void applyTheme() {
        if (Ui.isDark()) {
            C_BG = 0xFF111318;
            C_KEY = 0xFF2A2D34;
            C_MOD = 0xFF202329;
            C_ALT = 0xFF353A43;
            C_DOWN = 0xFF5B9BFF;
            C_TEXT = 0xFFF3F4F6;
            C_TEXT_DOWN = 0xFF08101C;
            C_FN = 0xFFFBBF24;
            C_FN_DIM = 0xFF3A2E13;
            C_SYM = 0xFF7CC8FF;
            C_EDGE = 0xFF41454E;
            C_SHADOW = 0xFF0A0B0E;
            C_SECOND = 0xFFA1A7B3;
        } else {
            C_BG = Ui.BG;
            C_KEY = 0xFFFFFFFF;
            C_MOD = 0xFFECEFF3;
            C_ALT = 0xFFE3E7EE;
            C_DOWN = Ui.ACCENT;
            C_TEXT = 0xFF111318;
            C_TEXT_DOWN = 0xFFFFFFFF;
            C_FN = 0xFFD97706;
            C_FN_DIM = 0xFFFEF3C7;
            C_SYM = 0xFF2563EB;
            C_EDGE = 0xFFE2E5EA;
            C_SHADOW = 0xFFD7DBE2;
            C_SECOND = 0xFF6B7280;
        }
    }

    public void setEngine(KeyEngine e) {
        this.engine = e;
        if (e != null) e.setVisualCallback(this::postInvalidateOnAnimation);
    }

    public KeyEngine getEngine() {
        return engine;
    }

    public void setSafeInsets(float l, float t, float r, float b) {
        this.insL = l;
        this.insT = t;
        this.insR = r;
        this.insB = b;
        rebuild();
        invalidate();
    }

    public void setEdgeGuardDp(int dp) {
        this.edgeGuardPx = Math.max(0, Math.round(dp * density));
        if (layout != null && layout.is87) rebuild();
    }

    public void cancelTouches() {
        for (int i = 0; i < presses.size(); i++) {
            Press p = presses.valueAt(i);
            if (engine != null) engine.keyUp(p.key, p.usage);
        }
        presses.clear();
        invalidate();
    }

    @Override
    protected void onSizeChanged(int w, int h, int ow, int oh) {
        super.onSizeChanged(w, h, ow, oh);
        rebuild();
    }

    private void rebuild() {
        boxes.clear();
        leftGuardPx = rightGuardPx = 0;
        if (layout == null || getWidth() == 0 || getHeight() == 0) return;
        float pad = dp(6);
        float availW = getWidth() - insL - insR - pad * 2;
        float availH = getHeight() - insT - insB - pad * 2;
        if (availW <= 1 || availH <= 1) return;
        float uw = availW / layout.unitsW;
        float uh = availH / layout.unitsH;
        float gap = dp(3);
        float minLeft = Float.MAX_VALUE;
        float maxRight = 0;
        for (KeyDef k : layout.keys) {
            float l = insL + pad + k.x * uw + gap / 2f;
            float t = insT + pad + k.y * uh + gap / 2f;
            float r = insL + pad + (k.x + k.w) * uw - gap / 2f;
            float b = insT + pad + (k.y + 1f) * uh - gap / 2f;
            boxes.add(new Box(k, l, t, r, b));
            if (l < minLeft) minLeft = l;
            if (r > maxRight) maxRight = r;
        }
        // The edge guard may only shrink the blank margin; it must never
        // swallow a real key such as the left Ctrl/Shift.
        leftGuardPx = Math.min(edgeGuardPx, Math.max(0, (int) minLeft - 1));
        // On a landscape display the cutout may consume only the left edge.
        // The compact right arrow must be tappable all the way to its edge.
        rightGuardPx = layout.is87
                ? Math.min(edgeGuardPx, Math.max(0, (int) (getWidth() - maxRight) - 1))
                : leftGuardPx;
    }

    @Override
    protected void onDraw(Canvas canvas) {
        super.onDraw(canvas);
        canvas.drawColor(C_BG);
        if (engine == null) return;
        boolean fn = engine.isFnActive();
        boolean sym = engine.isSymbolLayer();
        float radius = dp(12);

        for (Box b : boxes) {
            KeyDef k = b.key;
            boolean pressed = isPressed(k);
            boolean modHeld = k.isModifier() && engine.isModifierDown(k.modBit);
            boolean pending = k.isModifier() && engine.isPending(k.modBit);
            int use = k.usageFor(fn);
            char symChar = HidUsage.symbolFor(use);
            boolean showSymbol = sym && symChar != 0;

            // A real keycap: a soft shadow under the cap, then the cap itself.
            fill.setColor(C_SHADOW);
            RectF shadowRect = new RectF(b.rect);
            shadowRect.offset(0, dp(2.1f));
            canvas.drawRoundRect(shadowRect, radius, radius, fill);

            int color;
            if (pressed || modHeld) color = C_DOWN;
            else if (k.isFn() && fn) color = C_FN_DIM;
            else if (showSymbol) color = C_ALT;
            else if (k.isModifier()) color = C_MOD;
            else if (k.usage == 0x2C || k.usage == HidUsage.ENTER) color = C_ALT;
            else color = C_KEY;

            fill.setColor(color);
            canvas.drawRoundRect(b.rect, radius, radius, fill);

            // A single top-edge light line gives the cap a physical plane
            // without a gradient or a fake 3D bevel.
            stroke.setColor(pressed || modHeld ? C_DOWN : C_EDGE);
            stroke.setStrokeWidth(dp(0.8f));
            RectF edge = new RectF(b.rect);
            edge.inset(dp(1.2f), dp(1.2f));
            canvas.drawRoundRect(edge, radius - dp(1), radius - dp(1), stroke);

            if (pending) {
                stroke.setColor(C_FN);
                stroke.setStrokeWidth(dp(2));
                canvas.drawRoundRect(b.rect, radius, radius, stroke);
            }

            String label = showSymbol ? String.valueOf(symChar) : k.labelFor(fn);
            float size = 14f;
            if (label.length() > 6) size = 9f;
            else if (label.length() > 4) size = 10f;
            else if (label.length() > 2) size = 11.5f;
            if (showSymbol) size = 16f;
            if (k.usage == HidUsage.UP || k.usage == HidUsage.DOWN
                    || k.usage == HidUsage.LEFT || k.usage == HidUsage.RIGHT) {
                size = 18f;
            }
            text.setTypeface(labelFace);
            text.setTextSize(size * scaledDensity);
            text.setFakeBoldText(false);
            int labelColor = C_TEXT;
            if (pressed || modHeld) labelColor = C_TEXT_DOWN;
            else if (showSymbol) labelColor = C_SYM;
            else if (fn && k.hasFn()) labelColor = C_FN;
            text.setColor(labelColor);
            float cx = b.rect.centerX();
            float cy = b.rect.centerY() - (text.ascent() + text.descent()) / 2f;
            canvas.drawText(label, cx, cy, text);

            // Fn badge, top-right (amber, monospace: it is a code, not a label).
            if (!fn && k.hasFn() && k.fnLabel != null) {
                text.setTypeface(monoFace);
                text.setTextSize(7.5f * scaledDensity);
                text.setColor(pressed || modHeld ? C_TEXT_DOWN : C_FN);
                text.setTextAlign(Paint.Align.RIGHT);
                canvas.drawText(k.fnLabel, b.rect.right - dp(4), b.rect.top + dp(11), text);
                text.setTextAlign(Paint.Align.CENTER);
            }

            // Secondary legend: the shifted symbol, or the base key while the
            // symbol layer is active. Never let it collide with the Fn badge.
            if (symChar != 0) {
                text.setTypeface(monoFace);
                text.setTextSize(8f * scaledDensity);
                text.setColor(pressed || modHeld ? C_TEXT_DOWN : C_SECOND);
                if (showSymbol) {
                    text.setTextAlign(Paint.Align.RIGHT);
                    canvas.drawText(k.label, b.rect.right - dp(4),
                            b.rect.bottom - dp(4), text);
                } else {
                    boolean fnBadge = !fn && k.hasFn() && k.fnLabel != null;
                    text.setTextAlign(fnBadge ? Paint.Align.LEFT : Paint.Align.RIGHT);
                    float x = fnBadge ? b.rect.left + dp(4) : b.rect.right - dp(4);
                    canvas.drawText(String.valueOf(symChar), x,
                            b.rect.top + dp(11), text);
                }
                text.setTextAlign(Paint.Align.CENTER);
            }

            if (k.isFn() && engine.isFnLocked()) {
                text.setTypeface(monoFace);
                text.setTextSize(7f * scaledDensity);
                text.setColor(pressed ? C_TEXT_DOWN : C_FN);
                canvas.drawText("LOCK", b.rect.centerX(), b.rect.bottom - dp(4), text);
            }
        }

        if (fn) {
            fill.setColor(C_FN);
            canvas.drawRect(0, 0, getWidth(), dp(2), fill);
        }
        if (sym) {
            fill.setColor(C_SYM);
            canvas.drawRect(0, fn ? dp(2) : 0, getWidth(), fn ? dp(4) : dp(2), fill);
        }
    }

    private boolean isPressed(KeyDef k) {
        for (int i = 0; i < presses.size(); i++) {
            if (presses.valueAt(i).key == k) return true;
        }
        return false;
    }

    @Override
    public boolean onTouchEvent(MotionEvent e) {
        if (engine == null) return true;
        int action = e.getActionMasked();
        if (action == MotionEvent.ACTION_DOWN) {
            if (getParent() != null) getParent().requestDisallowInterceptTouchEvent(true);
        }
        if (action == MotionEvent.ACTION_DOWN || action == MotionEvent.ACTION_POINTER_DOWN) {
            int idx = e.getActionIndex();
            float x = e.getX(idx);
            float y = e.getY(idx);
            if ((leftGuardPx > 0 && x < leftGuardPx)
                    || (rightGuardPx > 0 && x > getWidth() - rightGuardPx)) return true;
            Box b = hit(x, y);
            if (b == null) return true;
            int usage = b.key.isModifier() || b.key.isFn()
                    ? 0 : b.key.usageFor(engine.isFnActive());
            presses.put(e.getPointerId(idx), new Press(b.key, usage));
            engine.keyDown(b.key);
            feedback();
            invalidate();
            return true;
        }
        if (action == MotionEvent.ACTION_UP || action == MotionEvent.ACTION_POINTER_UP) {
            int idx = e.getActionIndex();
            int id = e.getPointerId(idx);
            Press p = presses.get(id);
            if (p != null) {
                presses.remove(id);
                engine.keyUp(p.key, p.usage);
                invalidate();
            }
            return true;
        }
        if (action == MotionEvent.ACTION_CANCEL) {
            cancelTouches();
            return true;
        }
        return true;
    }

    private Box hit(float x, float y) {
        for (int i = boxes.size() - 1; i >= 0; i--) {
            Box b = boxes.get(i);
            if (b.rect.contains(x, y)) return b;
        }
        return null;
    }

    private void feedback() {
        if (!prefs.haptics()) return;
        int strength = Math.max(1, Math.min(4, prefs.hapticStrength()));
        int amp = 30 + strength * 50;
        try {
            if (vibrator != null && vibrator.hasVibrator()) {
                vibrator.vibrate(VibrationEffect.createOneShot(18, amp));
            }
        } catch (Exception ignored) {
        }
        if (prefs.sound() && audio != null) {
            try {
                audio.playSoundEffect(AudioManager.FX_KEYPRESS_STANDARD, 0.7f);
            } catch (Exception ignored) {
            }
        }
    }

    private float dp(float v) {
        return v * density;
    }

    private static final class Box {
        final KeyDef key;
        final RectF rect;

        Box(KeyDef key, float l, float t, float r, float b) {
            this.key = key;
            this.rect = new RectF(l, t, r, b);
        }
    }

    private static final class Press {
        final KeyDef key;
        final int usage;

        Press(KeyDef key, int usage) {
            this.key = key;
            this.usage = usage;
        }
    }
}
