package com.pckey.emergency.view;

import android.animation.ValueAnimator;
import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.RectF;
import android.view.View;
import android.view.animation.DecelerateInterpolator;

import com.pckey.emergency.Ui;

/** A compact 48x28dp switch that belongs to this app's palette, not the ROM theme. */
public final class ToggleView extends View {
    public interface OnCheckedChangeListener {
        void onCheckedChanged(boolean checked);
    }

    private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final RectF track = new RectF();
    private boolean checked;
    private float position;
    private OnCheckedChangeListener listener;
    private ValueAnimator animator;

    public ToggleView(Context c) {
        super(c);
        setClickable(true);
        setFocusable(true);
        setContentDescription("开关");
    }

    public boolean isChecked() {
        return checked;
    }

    public void setChecked(boolean value) {
        if (checked == value) return;
        checked = value;
        animateTo(value ? 1f : 0f);
        invalidate();
    }

    public void setOnCheckedChangeListener(OnCheckedChangeListener l) {
        listener = l;
    }

    @Override
    protected void onMeasure(int widthMeasureSpec, int heightMeasureSpec) {
        int w = (int) (48 * getResources().getDisplayMetrics().density);
        int h = (int) (48 * getResources().getDisplayMetrics().density);
        setMeasuredDimension(resolveSize(w, widthMeasureSpec),
                resolveSize(h, heightMeasureSpec));
    }

    @Override
    protected void onDraw(Canvas canvas) {
        super.onDraw(canvas);
        float trackH = 28 * getResources().getDisplayMetrics().density;
        float top = (getHeight() - trackH) / 2f;
        float radius = trackH / 2f;
        track.set(0, top, getWidth(), top + trackH);
        paint.setStyle(Paint.Style.FILL);
        paint.setColor(checked ? Ui.ACCENT : Ui.HAIRLINE);
        canvas.drawRoundRect(track, radius, radius, paint);

        float inset = trackH * 0.18f;
        float thumbR = radius - inset;
        float left = inset + thumbR;
        float right = getWidth() - inset - thumbR;
        float cx = left + (right - left) * position;
        float cy = top + trackH / 2f;
        paint.setColor(0x33000000);
        canvas.drawCircle(cx, cy + trackH * 0.06f, thumbR, paint);
        paint.setColor(checked ? (Ui.isDark() ? 0xFFFFF6EE : 0xFFFFFFFF) : Ui.MUTED);
        canvas.drawCircle(cx, cy, thumbR, paint);
    }

    @Override
    public boolean performClick() {
        super.performClick();
        checked = !checked;
        animateTo(checked ? 1f : 0f);
        if (listener != null) listener.onCheckedChanged(checked);
        invalidate();
        return true;
    }

    private void animateTo(float target) {
        if (animator != null) animator.cancel();
        animator = ValueAnimator.ofFloat(position, target);
        animator.setDuration(160);
        animator.setInterpolator(new DecelerateInterpolator());
        animator.addUpdateListener(a -> {
            position = (float) a.getAnimatedValue();
            invalidate();
        });
        animator.start();
    }
}
