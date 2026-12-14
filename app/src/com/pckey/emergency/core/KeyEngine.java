package com.pckey.emergency.core;

/**
 * Pure-Java key state machine shared by every transport and by the IME.
 * It owns modifier bits, the six-key HID rollover window, one-shot modifiers
 * and the Fn layer. It never touches Android APIs, so it can be unit tested
 * on a desktop JVM.
 */
public final class KeyEngine {
    public interface Output {
        /** Full HID-style state: modifier bitmap + up to six pressed usages. */
        void state(int mods, int[] usages);

        /** Semantic single key event, used by the IME path. */
        void key(int usage, boolean down, int mods);

        /** Explicit "all keys up" notification for lossy transports. */
        void releaseAll();
    }

    private final Output out;
    private boolean oneShotEnabled = true;

    private int mods;
    private int pending;
    private int dirty;
    private boolean symbolLayer;

    private final boolean[] down = new boolean[256];
    private final int[] applied = new int[256];
    private final boolean[] symbolShift = new boolean[256];
    private final int[] usages = new int[6];
    private int count;

    private boolean fnHeld;
    private boolean fnLocked;
    private boolean fnUsed;
    private long fnDownAt;

    private Runnable visual;

    public KeyEngine(Output out) {
        this.out = out;
    }

    public void setOneShotEnabled(boolean enabled) {
        this.oneShotEnabled = enabled;
    }

    public void setVisualCallback(Runnable r) {
        this.visual = r;
    }

    public boolean isFnActive() {
        return fnHeld || fnLocked;
    }

    public boolean isFnLocked() {
        return fnLocked;
    }

    public int getMods() {
        return mods;
    }

    public boolean isModifierDown(int bit) {
        return (mods & bit) != 0;
    }

    public boolean isPending(int bit) {
        return (pending & bit) != 0;
    }

    public boolean isAnyKeyDown() {
        return count > 0 || mods != 0 || pending != 0;
    }

    public boolean isSymbolLayer() {
        return symbolLayer;
    }

    /** Symbol layer makes 1..0 and punctuation send their shifted symbol. */
    public void setSymbolLayer(boolean on) {
        if (symbolLayer != on) {
            symbolLayer = on;
            fireVisual();
        }
    }

    public void keyDown(KeyDef k) {
        if (k.isFn()) {
            fnHeld = true;
            fnUsed = false;
            fnDownAt = System.currentTimeMillis();
            fireVisual();
            return;
        }
        if (k.isModifier()) {
            int bit = k.modBit;
            if ((mods & bit) == 0) {
                mods |= bit;
                out.state(mods, snapshot());
                out.key(HidUsage.modUsage(bit), true, mods);
                fireVisual();
            }
            return;
        }

        int use = k.usageFor(isFnActive());
        if (use <= 0 || use > 255 || down[use] || count >= 6) return;
        if (fnHeld) fnUsed = true;

        int active = mods | pending;
        if (mods != 0) dirty |= mods;

        // Symbol layer: an implicit Shift for this key only. If the user is
        // already holding Shift (or one-shot Shift is pending), do not add it.
        if (symbolLayer && HidUsage.symbolFor(use) != 0
                && (active & (HidUsage.MOD_LSHIFT | HidUsage.MOD_RSHIFT)) == 0) {
            active |= HidUsage.MOD_LSHIFT;
            symbolShift[use] = true;
        }

        if (pending != 0) {
            int p = pending;
            for (int i = 0; i < 8; i++) {
                if ((p & (1 << i)) != 0) {
                    out.key(HidUsage.LEFT_CTRL + i, true, active);
                }
            }
            applied[use] = p;
            pending = 0;
        }

        down[use] = true;
        usages[count++] = use;
        out.state(active, snapshot());
        out.key(use, true, active);
        fireVisual();
    }

    /**
     * @param usageAtDown the usage resolved when the finger went down, so a
     *                    Fn release mid-press cannot corrupt the key-up.
     */
    public void keyUp(KeyDef k, int usageAtDown) {
        if (k.isFn()) {
            long heldFor = System.currentTimeMillis() - fnDownAt;
            fnHeld = false;
            if (!fnUsed && heldFor < 350) fnLocked = !fnLocked;
            fireVisual();
            return;
        }
        if (k.isModifier()) {
            int bit = k.modBit;
            if ((mods & bit) != 0) {
                out.key(HidUsage.modUsage(bit), false, mods);
                mods &= ~bit;
                out.state(mods, snapshot());
                if (oneShotEnabled && (dirty & bit) == 0) pending |= bit;
                dirty &= ~bit;
            }
            fireVisual();
            return;
        }

        int use = usageAtDown;
        if (use <= 0 || use > 255 || !down[use]) return;
        int active = mods | applied[use];
        if (symbolShift[use]) active |= HidUsage.MOD_LSHIFT;
        down[use] = false;
        symbolShift[use] = false;
        removeUsage(use);
        out.key(use, false, active);
        out.state(mods, snapshot());

        int p = applied[use];
        applied[use] = 0;
        if (p != 0) {
            for (int i = 0; i < 8; i++) {
                if ((p & (1 << i)) != 0) {
                    out.key(HidUsage.LEFT_CTRL + i, false, mods);
                }
            }
        }
        fireVisual();
    }

    /** Clears every modifier and pressed key; safe to call from any UI state. */
    public void releaseAll() {
        for (int i = 0; i < 256; i++) {
            if (down[i]) out.key(i, false, mods);
        }
        for (int i = 0; i < 8; i++) {
            if ((mods & (1 << i)) != 0) out.key(HidUsage.LEFT_CTRL + i, false, 0);
        }
        for (int i = 0; i < 256; i++) {
            down[i] = false;
            applied[i] = 0;
            symbolShift[i] = false;
        }
        count = 0;
        mods = 0;
        pending = 0;
        dirty = 0;
        fnHeld = false;
        fnLocked = false;
        fnUsed = false;
        out.state(0, new int[0]);
        out.releaseAll();
        fireVisual();
    }

    private int[] snapshot() {
        int[] r = new int[count];
        System.arraycopy(usages, 0, r, 0, count);
        return r;
    }

    private void removeUsage(int use) {
        for (int i = 0; i < count; i++) {
            if (usages[i] == use) {
                System.arraycopy(usages, i + 1, usages, i, count - i - 1);
                count--;
                usages[count] = 0;
                return;
            }
        }
    }

    private void fireVisual() {
        if (visual != null) visual.run();
    }
}
