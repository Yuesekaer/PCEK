package com.pckey.emergency.core;

/** One physical key on the on-screen keyboard. */
public final class KeyDef {
    public static final int FLAG_FN = 1;
    public static final int FLAG_MOD = 1 << 1;

    public final String label;
    public final int usage;
    public final int modBit;
    public final int flags;
    public final String fnLabel;
    public final int fnUsage;

    public float x, y, w, h = 1f;

    public KeyDef(String label, int usage) {
        this(label, usage, 0, 0, null, 0);
    }

    public KeyDef(String label, int usage, int modBit, int flags, String fnLabel, int fnUsage) {
        this.label = label;
        this.usage = usage;
        this.modBit = modBit;
        this.flags = flags;
        this.fnLabel = fnLabel;
        this.fnUsage = fnUsage;
    }

    public KeyDef at(float x, float y, float w) {
        this.x = x;
        this.y = y;
        this.w = w;
        return this;
    }

    public boolean isFn() {
        return (flags & FLAG_FN) != 0;
    }

    public boolean isModifier() {
        return (flags & FLAG_MOD) != 0;
    }

    public boolean hasFn() {
        return fnUsage != 0;
    }

    public int usageFor(boolean fn) {
        return fn && fnUsage != 0 ? fnUsage : usage;
    }

    public String labelFor(boolean fn) {
        return fn && fnLabel != null ? fnLabel : label;
    }

    @Override
    public String toString() {
        return label + "@" + x + "," + y;
    }
}
