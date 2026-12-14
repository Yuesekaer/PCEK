package com.pckey.emergency.view;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RectF;
import android.view.View;

import com.pckey.emergency.Ui;

/** Thin line glyphs for the five transports; drawn, never an emoji or a letter tile. */
public final class ChannelGlyph extends View {
    private final String kind;
    private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Path path = new Path();
    private final RectF oval = new RectF();
    private int tint = Ui.MUTED;

    public ChannelGlyph(Context c, String kind) {
        super(c);
        this.kind = kind;
        paint.setStyle(Paint.Style.STROKE);
        paint.setStrokeCap(Paint.Cap.ROUND);
        paint.setStrokeJoin(Paint.Join.ROUND);
        setLayerType(LAYER_TYPE_SOFTWARE, null);
        setContentDescription(kind);
    }

    public void setTint(int color) {
        if (tint == color) return;
        tint = color;
        invalidate();
    }

    @Override
    protected void onMeasure(int widthMeasureSpec, int heightMeasureSpec) {
        int size = (int) (40 * getResources().getDisplayMetrics().density);
        setMeasuredDimension(resolveSize(size, widthMeasureSpec),
                resolveSize(size, heightMeasureSpec));
    }

    @Override
    protected void onDraw(Canvas canvas) {
        super.onDraw(canvas);
        float size = Math.min(getWidth(), getHeight()) * 0.62f;
        float s = size / 24f;
        canvas.save();
        canvas.translate((getWidth() - size) / 2f, (getHeight() - size) / 2f);
        canvas.scale(s, s);
        paint.setColor(tint);
        paint.setStrokeWidth(1.7f);
        path.reset();
        switch (kind) {
            case "bt":
                path.moveTo(12, 3); path.lineTo(12, 21);
                path.moveTo(12, 3); path.lineTo(18, 8); path.lineTo(6, 16);
                path.moveTo(12, 21); path.lineTo(18, 16); path.lineTo(6, 8);
                canvas.drawPath(path, paint);
                break;
            case "usb":
                path.moveTo(12, 20); path.lineTo(12, 8);
                path.moveTo(8, 8); path.lineTo(16, 8);
                path.moveTo(9, 8); path.lineTo(9, 5);
                path.moveTo(15, 8); path.lineTo(15, 5);
                path.moveTo(12, 15); path.lineTo(7, 11); path.lineTo(7, 9);
                path.moveTo(12, 13); path.lineTo(17, 10); path.lineTo(17, 8);
                canvas.drawPath(path, paint);
                canvas.drawCircle(12, 7, 1.4f, fill());
                break;
            case "adb":
                oval.set(3, 5, 21, 19);
                canvas.drawRoundRect(oval, 2.5f, 2.5f, paint);
                path.moveTo(7, 10); path.lineTo(10, 12); path.lineTo(7, 14);
                path.moveTo(13, 15); path.lineTo(17, 15);
                canvas.drawPath(path, paint);
                break;
            case "net":
                canvas.drawCircle(12, 18, 1.5f, fill());
                oval.set(3.5f, 8.5f, 20.5f, 25.5f); canvas.drawArc(oval, 215, 110, false, paint);
                oval.set(6.5f, 11.5f, 17.5f, 22.5f); canvas.drawArc(oval, 215, 110, false, paint);
                oval.set(9.5f, 14.5f, 14.5f, 19.5f); canvas.drawArc(oval, 215, 110, false, paint);
                break;
            case "ime":
            default:
                oval.set(2.5f, 6.5f, 21.5f, 17.5f);
                canvas.drawRoundRect(oval, 2.5f, 2.5f, paint);
                for (int row = 0; row < 2; row++) {
                    for (int col = 0; col < 5; col++) {
                        canvas.drawCircle(6.5f + col * 2.7f, 9.8f + row * 2.6f, 0.65f, fill());
                    }
                }
                path.moveTo(7, 15); path.lineTo(17, 15);
                canvas.drawPath(path, paint);
                break;
        }
        canvas.restore();
    }

    private Paint fill() {
        paint.setStyle(Paint.Style.FILL);
        Paint p = new Paint(paint);
        paint.setStyle(Paint.Style.STROKE);
        return p;
    }
}
