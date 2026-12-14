package com.pckey.emergency.core;

/** USB HID keyboard usage IDs (HID Usage Tables, Keyboard/Keypad page 0x07). */
public final class HidUsage {
    private HidUsage() {}

    public static final int A = 0x04, B = 0x05, C = 0x06, D = 0x07, E = 0x08,
            F = 0x09, G = 0x0A, H = 0x0B, I = 0x0C, J = 0x0D, K = 0x0E, L = 0x0F,
            M = 0x10, N = 0x11, O = 0x12, P = 0x13, Q = 0x14, R = 0x15, S = 0x16,
            T = 0x17, U = 0x18, V = 0x19, W = 0x1A, X = 0x1B, Y = 0x1C, Z = 0x1D;

    public static final int NUM_1 = 0x1E, NUM_2 = 0x1F, NUM_3 = 0x20, NUM_4 = 0x21,
            NUM_5 = 0x22, NUM_6 = 0x23, NUM_7 = 0x24, NUM_8 = 0x25, NUM_9 = 0x26,
            NUM_0 = 0x27;

    public static final int ENTER = 0x28, ESC = 0x29, BACKSPACE = 0x2A, TAB = 0x2B,
            SPACE = 0x2C, MINUS = 0x2D, EQUALS = 0x2E, LEFT_BRACKET = 0x2F,
            RIGHT_BRACKET = 0x30, BACKSLASH = 0x31, NON_US = 0x32, SEMICOLON = 0x33,
            APOSTROPHE = 0x34, GRAVE = 0x35, COMMA = 0x36, PERIOD = 0x37, SLASH = 0x38,
            CAPS_LOCK = 0x39;

    public static final int F1 = 0x3A, F2 = 0x3B, F3 = 0x3C, F4 = 0x3D, F5 = 0x3E,
            F6 = 0x3F, F7 = 0x40, F8 = 0x41, F9 = 0x42, F10 = 0x43, F11 = 0x44, F12 = 0x45;

    public static final int PRINT_SCREEN = 0x46, SCROLL_LOCK = 0x47, PAUSE = 0x48,
            INSERT = 0x49, HOME = 0x4A, PAGE_UP = 0x4B, DELETE = 0x4C, END = 0x4D,
            PAGE_DOWN = 0x4E, RIGHT = 0x4F, LEFT = 0x50, DOWN = 0x51, UP = 0x52;

    public static final int MENU = 0x65;

    public static final int LEFT_CTRL = 0xE0, LEFT_SHIFT = 0xE1, LEFT_ALT = 0xE2,
            LEFT_GUI = 0xE3, RIGHT_CTRL = 0xE4, RIGHT_SHIFT = 0xE5, RIGHT_ALT = 0xE6,
            RIGHT_GUI = 0xE7;

    public static final int MOD_LCTRL = 1, MOD_LSHIFT = 1 << 1, MOD_LALT = 1 << 2,
            MOD_LGUI = 1 << 3, MOD_RCTRL = 1 << 4, MOD_RSHIFT = 1 << 5,
            MOD_RALT = 1 << 6, MOD_RGUI = 1 << 7;

    /** HID usage for a modifier bitmap bit. */
    public static int modUsage(int bit) {
        for (int i = 0; i < 8; i++) {
            if ((bit & (1 << i)) != 0) return LEFT_CTRL + i;
        }
        return 0;
    }

    public static int modIndex(int bit) {
        for (int i = 0; i < 8; i++) {
            if ((bit & (1 << i)) != 0) return i;
        }
        return -1;
    }

    /** Usage for an uppercase ASCII letter. */
    public static int letter(char c) {
        if (c >= 'a' && c <= 'z') c = (char) (c - 32);
        if (c < 'A' || c > 'Z') return 0;
        return A + (c - 'A');
    }

    /** US-layout character produced by a usage, or 0 when not printable. */
    public static char charFor(int usage, boolean shift) {
        if (usage >= A && usage <= Z) {
            char c = (char) ('a' + (usage - A));
            return shift ? (char) (c - 32) : c;
        }
        if (usage >= NUM_1 && usage <= NUM_0) {
            int d = (usage - NUM_1 + 1) % 10;
            if (!shift) return (char) ('0' + d);
            return "!@#$%^&*()".charAt(d == 0 ? 9 : d - 1);
        }
        switch (usage) {
            case MINUS: return shift ? '_' : '-';
            case EQUALS: return shift ? '+' : '=';
            case LEFT_BRACKET: return shift ? '{' : '[';
            case RIGHT_BRACKET: return shift ? '}' : ']';
            case BACKSLASH: return shift ? '|' : '\\';
            case SEMICOLON: return shift ? ':' : ';';
            case APOSTROPHE: return shift ? '"' : '\'';
            case GRAVE: return shift ? '~' : '`';
            case COMMA: return shift ? '<' : ',';
            case PERIOD: return shift ? '>' : '.';
            case SLASH: return shift ? '?' : '/';
            case SPACE: return ' ';
            default: return 0;
        }
    }

    /** Shifted character for the symbol layer; 0 for keys without one. */
    public static char symbolFor(int usage) {
        if (usage >= A && usage <= Z) return 0;
        char c = charFor(usage, true);
        return c == charFor(usage, false) ? 0 : c;
    }
}
