package com.pckey.emergency;

import android.app.Dialog;
import android.content.Context;
import android.graphics.Color;
import android.graphics.drawable.ColorDrawable;
import android.graphics.drawable.GradientDrawable;
import android.os.Build;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowInsets;
import android.view.WindowManager;
import android.widget.LinearLayout;
import android.widget.TextView;

/** Small programmatic styling helpers; the app intentionally has no UI library dependency. */
public final class Ui {
    private Ui() {}

    public static final String VERSION = com.pckey.emergency.core.Protocol.APP_VERSION;
    public static final int VERSION_CODE = com.pckey.emergency.core.Protocol.APP_VERSION_CODE;
    public static final int RADIUS_CARD = 24;

    public static TextView byLink(Context c) {
        TextView by = tv(c, "By：Yuesekaer", 12, ACCENT, true);
        by.setGravity(Gravity.CENTER);
        by.setPaintFlags(by.getPaintFlags() | android.graphics.Paint.UNDERLINE_TEXT_FLAG);
        by.setClickable(true);
        by.setOnClickListener(v -> {
            try {
                c.startActivity(new android.content.Intent(android.content.Intent.ACTION_VIEW,
                        android.net.Uri.parse("https://github.com/Yuesekaer")));
            } catch (Throwable t) {
                android.widget.Toast.makeText(c, "无法打开浏览器",
                        android.widget.Toast.LENGTH_SHORT).show();
            }
        });
        return by;
    }

    public static int BG;
    public static int CARD;
    public static int CARD_HI;
    public static int HAIRLINE;
    public static int TEXT;
    public static int MUTED;
    public static int DIM;
    public static int ACCENT;
    public static int ACCENT_DARK;
    public static int GREEN;
    public static int AMBER;
    public static int INFO;
    public static int RED;

    private static boolean dark;

    static { applyTheme(false); }

    public static boolean isDark() {
        return dark;
    }

    public static void applySystemBarAppearance(android.view.Window w) {
        try {
            android.view.View decor = w.getDecorView();
            int flags = decor.getSystemUiVisibility();
            if (dark) flags &= ~android.view.View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR;
            else flags |= android.view.View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR;
            if (android.os.Build.VERSION.SDK_INT >= 26) {
                if (dark) flags &= ~android.view.View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR;
                else flags |= android.view.View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR;
            }
            decor.setSystemUiVisibility(flags);
            if (android.os.Build.VERSION.SDK_INT >= 30) {
                android.view.WindowInsetsController c = decor.getWindowInsetsController();
                if (c != null) {
                    int appearance = android.view.WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS
                            | android.view.WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS;
                    c.setSystemBarsAppearance(dark ? 0 : appearance, appearance);
                }
            }
        } catch (Throwable ignored) {
        }
    }

    public static void applyTheme(Context c) {
        applyTheme(AppPrefs.get(c).darkTheme());
    }

    public static void applyTheme(boolean useDark) {
        dark = useDark;
        if (useDark) {
            BG = 0xFF111318;
            CARD = 0xFF1B1D23;
            CARD_HI = 0xFF252830;
            HAIRLINE = 0xFF343841;
            TEXT = 0xFFF3F4F6;
            MUTED = 0xFFA1A7B3;
            DIM = 0xFF7C8390;
            ACCENT = 0xFF5B9BFF;
            ACCENT_DARK = 0xFF08101C;
            GREEN = 0xFF34D399;
            AMBER = 0xFFFBBF24;
            INFO = 0xFF7CC8FF;
            RED = 0xFFF87171;
        } else {
            BG = 0xFFF4F5F7;
            CARD = 0xFFFFFFFF;
            CARD_HI = 0xFFF2F3F5;
            HAIRLINE = 0xFFE5E7EB;
            TEXT = 0xFF111318;
            MUTED = 0xFF6B7280;
            DIM = 0xFF9CA3AF;
            ACCENT = 0xFF3B82F6;
            ACCENT_DARK = 0xFFFFFFFF;
            GREEN = 0xFF10B981;
            AMBER = 0xFFD97706;
            INFO = 0xFF2563EB;
            RED = 0xFFDC2626;
        }
    }

    public static int dp(Context c, float v) {
        return Math.round(TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v,
                c.getResources().getDisplayMetrics()));
    }

    public static LinearLayout sheetActions(Context c) {
        LinearLayout row = new LinearLayout(c);
        row.setOrientation(LinearLayout.HORIZONTAL);
        row.setGravity(Gravity.END | Gravity.CENTER_VERTICAL);
        row.setPadding(0, dp(c, 10), 0, 0);
        return row;
    }

    public static TextView sheetButton(Context c, String text, boolean primary, Runnable action) {
        TextView b = tv(c, text, 13, primary ? ACCENT_DARK : TEXT, true);
        b.setGravity(Gravity.CENTER);
        b.setSingleLine(true);
        b.setPadding(dp(c, 16), dp(c, 12), dp(c, 16), dp(c, 12));
        b.setBackground(round(primary ? ACCENT : CARD_HI, 22, c));
        b.setClickable(true);
        b.setOnClickListener(v -> action.run());
        return b;
    }

    public static Dialog sheet(final Context c, String title, View body) {
        final Dialog d = new Dialog(c);
        d.requestWindowFeature(Window.FEATURE_NO_TITLE);
        LinearLayout card = new LinearLayout(c);
        card.setOrientation(LinearLayout.VERTICAL);
        card.setPadding(dp(c, 22), dp(c, 18), dp(c, 22), dp(c, 16));
        card.setBackground(roundStroke(CARD, 28, HAIRLINE, 1, c));
        card.setElevation(dp(c, 14));
        TextView t = tv(c, title, 20, TEXT, true);
        card.addView(t, new LinearLayout.LayoutParams(-1, -2));
        if (body != null) {
            LinearLayout.LayoutParams blp = new LinearLayout.LayoutParams(-1, -2);
            blp.topMargin = dp(c, 12);
            card.addView(body, blp);
        }
        d.setContentView(card);
        Window w = d.getWindow();
        if (w != null) {
            w.setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
            w.addFlags(WindowManager.LayoutParams.FLAG_DIM_BEHIND);
            w.setDimAmount(0.45f);
            w.getAttributes().windowAnimations = 0;
        }
        d.setOnShowListener(x -> {
            Window win = d.getWindow();
            if (win != null) {
                int screen = c.getResources().getDisplayMetrics().widthPixels;
                int width = Math.min(screen - dp(c, 32), dp(c, 560));
                win.setLayout(width, ViewGroup.LayoutParams.WRAP_CONTENT);
            }
        });
        return d;
    }

    public static GradientDrawable round(int color, float radiusDp, Context c) {
        GradientDrawable d = new GradientDrawable();
        d.setColor(color);
        d.setCornerRadius(dp(c, radiusDp));
        return d;
    }

    public static GradientDrawable gradient(Context c) {
        return new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,
                new int[]{BG, BG});
    }

    public static GradientDrawable roundStroke(int color, float radiusDp, int strokeColor,
                                               float strokeDp, Context c) {
        GradientDrawable d = round(color, radiusDp, c);
        d.setStroke(dp(c, strokeDp), strokeColor);
        return d;
    }

    public static TextView tv(Context c, CharSequence s, float sp, int color, boolean bold) {
        TextView t = new TextView(c);
        t.setText(s);
        t.setTextSize(TypedValue.COMPLEX_UNIT_SP, sp);
        t.setTextColor(color);
        android.graphics.Typeface face = android.graphics.Typeface.create(
                bold ? "sans-serif-medium" : "sans-serif",
                android.graphics.Typeface.NORMAL);
        t.setTypeface(face);
        t.setLineSpacing(dp(c, 3), 1f);
        return t;
    }

    public static TextView mono(Context c, CharSequence s, float sp, int color, boolean bold) {
        TextView t = new TextView(c);
        t.setText(s);
        t.setTextSize(TypedValue.COMPLEX_UNIT_SP, sp);
        t.setTextColor(color);
        t.setTypeface(android.graphics.Typeface.create("monospace",
                bold ? android.graphics.Typeface.BOLD : android.graphics.Typeface.NORMAL));
        t.setLineSpacing(dp(c, 2), 1f);
        return t;
    }

    /** A small press response that never moves layout. */
    public static void press(final View v) {
        v.setOnTouchListener((view, event) -> {
            switch (event.getActionMasked()) {
                case android.view.MotionEvent.ACTION_DOWN:
                    view.animate().scaleX(0.985f).scaleY(0.985f)
                            .setDuration(90).start();
                    break;
                case android.view.MotionEvent.ACTION_UP:
                case android.view.MotionEvent.ACTION_CANCEL:
                    view.animate().scaleX(1f).scaleY(1f)
                            .setDuration(140).start();
                    break;
            }
            return false;
        });
    }

    public static LinearLayout row(Context c) {
        LinearLayout l = new LinearLayout(c);
        l.setOrientation(LinearLayout.HORIZONTAL);
        l.setGravity(android.view.Gravity.CENTER_VERTICAL);
        return l;
    }

    public static LinearLayout col(Context c) {
        LinearLayout l = new LinearLayout(c);
        l.setOrientation(LinearLayout.VERTICAL);
        return l;
    }

    public static void pad(View v, int l, int t, int r, int b) {
        v.setPadding(l, t, r, b);
    }

    public static void margins(View v, int l, int t, int r, int b) {
        ViewGroup.MarginLayoutParams lp = (ViewGroup.MarginLayoutParams) v.getLayoutParams();
        lp.setMargins(l, t, r, b);
        v.setLayoutParams(lp);
    }

    public static View divider(Context c) {
        View v = new View(c);
        v.setBackgroundColor(HAIRLINE);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, dp(c, 1));
        lp.topMargin = dp(c, 14);
        lp.bottomMargin = dp(c, 14);
        v.setLayoutParams(lp);
        return v;
    }

    public static TextView button(Context c, String label, boolean primary) {
        TextView b = tv(c, label, 15, primary ? ACCENT_DARK : TEXT, true);
        b.setGravity(android.view.Gravity.CENTER);
        b.setPadding(dp(c, 18), dp(c, 14), dp(c, 18), dp(c, 14));
        if (primary) {
            b.setBackground(round(ACCENT, 24, c));
        } else {
            b.setBackground(roundStroke(CARD_HI, 24, HAIRLINE, 1, c));
        }
        b.setClickable(true);
        b.setFocusable(true);
        press(b);
        return b;
    }

    /**
     * Keeps content out of the status/navigation bars and display cutout on
     * Android 15+, where targetSdk 35 enforces edge-to-edge drawing.
     */
    public static void applySystemBarPadding(final View v) {
        v.setOnApplyWindowInsetsListener((view, insets) -> {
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
            view.setPadding(l, t, r, b);
            return insets;
        });
    }
}
