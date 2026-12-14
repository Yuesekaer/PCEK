package com.pckey.emergency;

import android.app.Activity;
import android.os.Bundle;
import android.graphics.Typeface;
import android.text.SpannableStringBuilder;
import android.text.Spanned;
import android.text.style.StyleSpan;
import android.view.Gravity;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;

/** Offline user manual shown inside the app. Wording comes from the author's original Markdown. */
public final class HelpActivity extends Activity {

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        Ui.applyTheme(this);
        Ui.applySystemBarAppearance(getWindow());
        getWindow().setStatusBarColor(Ui.BG);
        getWindow().setNavigationBarColor(Ui.BG);
        ScrollView sv = new ScrollView(this);
        sv.setBackground(Ui.gradient(this));
        Ui.applySystemBarPadding(sv);
        LinearLayout root = Ui.col(this);
        root.setPadding(dp(20), dp(16), dp(20), dp(30));
        sv.addView(root);

        TextView back = Ui.tv(this, "‹  返回", 14, Ui.ACCENT, true);
        back.setPadding(0, dp(4), 0, dp(14));
        back.setOnClickListener(v -> finish());
        root.addView(back);

        root.addView(Ui.tv(this, "使用帮助", 24, Ui.TEXT, true));
        root.addView(Ui.tv(this, "版本 " + Ui.VERSION, 12, Ui.MUTED, false),
                lp(-1, -2, 0, 4, 0, 16));

        renderMarkdown(root, readRaw());

        root.addView(Ui.byLink(this), lp(-1, -2, 0, 24, 0, 0));

        TextView foot = Ui.tv(this, "PCEK · v" + Ui.VERSION, 10.5f, Ui.DIM, false);
        foot.setGravity(Gravity.CENTER);
        root.addView(foot, lp(-1, -2, 0, 8, 0, 0));

        setContentView(sv);
        Ui.applySystemBarAppearance(getWindow());
    }

    private String readRaw() {
        try (InputStream in = getResources().openRawResource(
                getResources().getIdentifier("help_mobile", "raw", getPackageName()));
             ByteArrayOutputStream out = new ByteArrayOutputStream()) {
            byte[] buf = new byte[4096];
            int n;
            while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
            return out.toString(StandardCharsets.UTF_8.name());
        } catch (Throwable t) {
            return "使用帮助加载失败，请查看 docs/使用帮助(手机).md。";
        }
    }

    private void renderMarkdown(LinearLayout root, String md) {
        for (String raw : md.split("\\r?\\n")) {
            String line = raw.trim();
            if (line.isEmpty() || line.equals("---")) continue;
            boolean heading = line.startsWith("#");
            while (line.startsWith("#")) line = line.substring(1).trim();
            line = line.replace("__", "").trim();
            if (line.equals("使用帮助") || (heading && line.startsWith("版本 "))) continue;
            if (line.startsWith("- ")) line = "• " + line.substring(2).trim();
            if (heading) h(root, line);
            else p(root, line);
        }
    }

    @Override
    protected void onResume() {
        super.onResume();
        Ui.applySystemBarAppearance(getWindow());
        getWindow().setStatusBarColor(Ui.BG);
        getWindow().setNavigationBarColor(Ui.BG);
    }

    private void h(LinearLayout root, String s) {
        TextView t = Ui.tv(this, markdown(s), 16, Ui.TEXT, true);
        t.setPadding(dp(4), dp(18), 0, dp(6));
        root.addView(t);
    }

    private void p(LinearLayout root, String s) {
        TextView t = Ui.tv(this, markdown(s), 12.5f, Ui.MUTED, false);
        t.setLineSpacing(dp(5), 1f);
        t.setPadding(dp(4), 0, dp(4), dp(4));
        root.addView(t);
    }

    /** Preserve the author's **bold** runs instead of dumping the asterisks. */
    private CharSequence markdown(String s) {
        SpannableStringBuilder out = new SpannableStringBuilder();
        String[] parts = s.split("\\*\\*", -1);
        for (int i = 0; i < parts.length; i++) {
            if (parts[i].isEmpty()) continue;
            int start = out.length();
            out.append(parts[i]);
            if (i % 2 == 1) {
                out.setSpan(new StyleSpan(Typeface.BOLD), start, out.length(),
                        Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
            }
        }
        return out;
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
