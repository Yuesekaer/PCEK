package com.pckey.emergency.core;

import java.util.ArrayList;
import java.util.List;

/** Builds the two physical layouts: 87-key TKL and 61-key 60%. */
public final class Layouts {
    private Layouts() {}

    public static final class Layout {
        public final boolean is87;
        public final List<KeyDef> keys;
        public final float unitsW;
        public final float unitsH;

        Layout(boolean is87, List<KeyDef> keys, float unitsW, float unitsH) {
            this.is87 = is87;
            this.keys = keys;
            this.unitsW = unitsW;
            this.unitsH = unitsH;
        }

        public int size() {
            return keys.size();
        }
    }

    public static Layout build(boolean is87) {
        return is87 ? build87() : build61();
    }

    private static void add(List<KeyDef> l, String label, int usage, float x, float y, float w) {
        l.add(new KeyDef(label, usage).at(x, y, w));
    }

    private static void addFn(List<KeyDef> l, String label, int usage,
                              float x, float y, float w, String fnLabel, int fnUsage) {
        l.add(new KeyDef(label, usage, 0, 0, fnLabel, fnUsage).at(x, y, w));
    }

    private static void addLetter(List<KeyDef> l, char c, float x, float y, float w,
                                  String fnLabel, int fnUsage) {
        l.add(new KeyDef(String.valueOf(c), HidUsage.letter(c), 0, 0, fnLabel, fnUsage)
                .at(x, y, w));
    }

    private static void mod(List<KeyDef> l, String label, int bit, float x, float y, float w) {
        l.add(new KeyDef(label, 0, bit, KeyDef.FLAG_MOD, null, 0).at(x, y, w));
    }

    private static void fnKey(List<KeyDef> l, float x, float y, float w) {
        l.add(new KeyDef("Fn", 0, 0, KeyDef.FLAG_FN, null, 0).at(x, y, w));
    }

    private static final String[] FN_NUM = {"1", "2", "3", "4", "5", "6", "7", "8", "9", "0"};

    // ------------------------------------------------------------------ 87 TKL

    private static Layout build87() {
        List<KeyDef> l = new ArrayList<>(96);

        // Function row
        add(l, "Esc", HidUsage.ESC, 0, 0, 1);
        for (int i = 0; i < 12; i++) {
            add(l, "F" + (i + 1), HidUsage.F1 + i, 1 + i, 0, 1);
        }
        add(l, "PrtSc", HidUsage.PRINT_SCREEN, 15.25f, 0, 1);
        add(l, "ScrLk", HidUsage.SCROLL_LOCK, 16.25f, 0, 1);
        add(l, "Pause", HidUsage.PAUSE, 17.25f, 0, 1);

        // Number row
        add(l, "`", HidUsage.GRAVE, 0, 1, 1);
        for (int i = 0; i < 10; i++) {
            add(l, FN_NUM[i], HidUsage.NUM_1 + i, 1 + i, 1, 1);
        }
        add(l, "-", HidUsage.MINUS, 11, 1, 1);
        add(l, "=", HidUsage.EQUALS, 12, 1, 1);
        add(l, "Backspace", HidUsage.BACKSPACE, 13, 1, 2);

        // Q row
        add(l, "Tab", HidUsage.TAB, 0, 2, 1.5f);
        String q = "QWERTYUIOP";
        for (int i = 0; i < q.length(); i++) {
            add(l, String.valueOf(q.charAt(i)), HidUsage.letter(q.charAt(i)), 1.5f + i, 2, 1);
        }
        add(l, "[", HidUsage.LEFT_BRACKET, 11.5f, 2, 1);
        add(l, "]", HidUsage.RIGHT_BRACKET, 12.5f, 2, 1);
        add(l, "\\", HidUsage.BACKSLASH, 13.5f, 2, 1.5f);

        // Home row
        add(l, "Caps", HidUsage.CAPS_LOCK, 0, 3, 1.75f);
        String a = "ASDFGHJKL";
        for (int i = 0; i < a.length(); i++) {
            add(l, String.valueOf(a.charAt(i)), HidUsage.letter(a.charAt(i)), 1.75f + i, 3, 1);
        }
        add(l, ";", HidUsage.SEMICOLON, 10.75f, 3, 1);
        add(l, "'", HidUsage.APOSTROPHE, 11.75f, 3, 1);
        add(l, "Enter", HidUsage.ENTER, 12.75f, 3, 2.25f);

        // Bottom letter row
        mod(l, "Shift", HidUsage.MOD_LSHIFT, 0, 4, 2.25f);
        String z = "ZXCVBNM";
        for (int i = 0; i < z.length(); i++) {
            add(l, String.valueOf(z.charAt(i)), HidUsage.letter(z.charAt(i)), 2.25f + i, 4, 1);
        }
        add(l, ",", HidUsage.COMMA, 9.25f, 4, 1);
        add(l, ".", HidUsage.PERIOD, 10.25f, 4, 1);
        add(l, "/", HidUsage.SLASH, 11.25f, 4, 1);
        mod(l, "Shift", HidUsage.MOD_RSHIFT, 12.25f, 4, 2.75f);

        // Bottom row
        mod(l, "Ctrl", HidUsage.MOD_LCTRL, 0, 5, 1.25f);
        mod(l, "Win", HidUsage.MOD_LGUI, 1.25f, 5, 1.25f);
        mod(l, "Alt", HidUsage.MOD_LALT, 2.5f, 5, 1.25f);
        add(l, "Space", HidUsage.SPACE, 3.75f, 5, 6.25f);
        mod(l, "Alt", HidUsage.MOD_RALT, 10f, 5, 1.25f);
        mod(l, "Win", HidUsage.MOD_RGUI, 11.25f, 5, 1.25f);
        add(l, "Menu", HidUsage.MENU, 12.5f, 5, 1.25f);
        mod(l, "Ctrl", HidUsage.MOD_RCTRL, 13.75f, 5, 1.25f);

        // Navigation cluster
        add(l, "Ins", HidUsage.INSERT, 15.25f, 1, 1);
        add(l, "Home", HidUsage.HOME, 16.25f, 1, 1);
        add(l, "PgUp", HidUsage.PAGE_UP, 17.25f, 1, 1);
        add(l, "Del", HidUsage.DELETE, 15.25f, 2, 1);
        add(l, "End", HidUsage.END, 16.25f, 2, 1);
        add(l, "PgDn", HidUsage.PAGE_DOWN, 17.25f, 2, 1);

        // Both themes reuse the three navigation columns. Keep an empty row below
        // Del / End / PgDn and align the inverted T with Shift and Ctrl.
        float arrowX = 15.25f;
        add(l, "↑", HidUsage.UP, arrowX + 1, 4, 1);
        add(l, "←", HidUsage.LEFT, arrowX, 5, 1);
        add(l, "↓", HidUsage.DOWN, arrowX + 1, 5, 1);
        add(l, "→", HidUsage.RIGHT, arrowX + 2, 5, 1);

        return new Layout(true, l, arrowX + 3, 6f);
    }

    // ------------------------------------------------------------------ 61 key

    private static Layout build61() {
        List<KeyDef> l = new ArrayList<>(72);

        // Esc carries the grave/backtick on its Fn layer.
        addFn(l, "Esc", HidUsage.ESC, 0, 0, 1, "`", HidUsage.GRAVE);
        for (int i = 0; i < 10; i++) {
            addFn(l, FN_NUM[i], HidUsage.NUM_1 + i, 1 + i, 0, 1,
                    "F" + (i + 1), HidUsage.F1 + i);
        }
        addFn(l, "-", HidUsage.MINUS, 11, 0, 1, "F11", HidUsage.F11);
        addFn(l, "=", HidUsage.EQUALS, 12, 0, 1, "F12", HidUsage.F12);
        addFn(l, "Backspace", HidUsage.BACKSPACE, 13, 0, 2, "Del", HidUsage.DELETE);

        // Q row
        add(l, "Tab", HidUsage.TAB, 0, 1, 1.5f);
        addLetter(l, 'Q', 1.5f, 1, 1, "Ins", HidUsage.INSERT);
        addLetter(l, 'W', 2.5f, 1, 1, "Home", HidUsage.HOME);
        addLetter(l, 'E', 3.5f, 1, 1, "PgUp", HidUsage.PAGE_UP);
        String restQ = "RTYUIOP";
        for (int i = 0; i < restQ.length(); i++) {
            add(l, String.valueOf(restQ.charAt(i)), HidUsage.letter(restQ.charAt(i)),
                    4.5f + i, 1, 1);
        }
        add(l, "[", HidUsage.LEFT_BRACKET, 11.5f, 1, 1);
        add(l, "]", HidUsage.RIGHT_BRACKET, 12.5f, 1, 1);
        add(l, "\\", HidUsage.BACKSLASH, 13.5f, 1, 1.5f);

        // Home row
        add(l, "Caps", HidUsage.CAPS_LOCK, 0, 2, 1.75f);
        addLetter(l, 'A', 1.75f, 2, 1, "PrtSc", HidUsage.PRINT_SCREEN);
        addLetter(l, 'S', 2.75f, 2, 1, "ScrLk", HidUsage.SCROLL_LOCK);
        addLetter(l, 'D', 3.75f, 2, 1, "Pause", HidUsage.PAUSE);
        String restA = "FGHJKL";
        for (int i = 0; i < restA.length(); i++) {
            add(l, String.valueOf(restA.charAt(i)), HidUsage.letter(restA.charAt(i)),
                    4.75f + i, 2, 1);
        }
        add(l, ";", HidUsage.SEMICOLON, 10.75f, 2, 1);
        add(l, "'", HidUsage.APOSTROPHE, 11.75f, 2, 1);
        add(l, "Enter", HidUsage.ENTER, 12.75f, 2, 2.25f);

        // Bottom letter row
        mod(l, "Shift", HidUsage.MOD_LSHIFT, 0, 3, 2.25f);
        String z = "ZXCVBNM";
        for (int i = 0; i < z.length(); i++) {
            add(l, String.valueOf(z.charAt(i)), HidUsage.letter(z.charAt(i)), 2.25f + i, 3, 1);
        }
        add(l, ",", HidUsage.COMMA, 9.25f, 3, 1);
        add(l, ".", HidUsage.PERIOD, 10.25f, 3, 1);
        add(l, "/", HidUsage.SLASH, 11.25f, 3, 1);
        mod(l, "Shift", HidUsage.MOD_RSHIFT, 12.25f, 3, 2.75f);

        // Arrow/nav Fn aliases live on J K L I U N; see below.
        // Bottom row
        mod(l, "Ctrl", HidUsage.MOD_LCTRL, 0, 4, 1.25f);
        mod(l, "Win", HidUsage.MOD_LGUI, 1.25f, 4, 1.25f);
        mod(l, "Alt", HidUsage.MOD_LALT, 2.5f, 4, 1.25f);
        add(l, "Space", HidUsage.SPACE, 3.75f, 4, 6.25f);
        fnKey(l, 10f, 4, 1.25f);
        mod(l, "Alt", HidUsage.MOD_RALT, 11.25f, 4, 1.25f);
        mod(l, "Win", HidUsage.MOD_RGUI, 12.5f, 4, 1.25f);
        mod(l, "Ctrl", HidUsage.MOD_RCTRL, 13.75f, 4, 1.25f);

        // Attach arrow/nav Fn aliases to letter keys that were added plainly.
        patchFn(l, "I", "↑", HidUsage.UP);
        patchFn(l, "K", "↓", HidUsage.DOWN);
        patchFn(l, "J", "←", HidUsage.LEFT);
        patchFn(l, "L", "→", HidUsage.RIGHT);
        patchFn(l, "U", "End", HidUsage.END);
        patchFn(l, "N", "PgDn", HidUsage.PAGE_DOWN);

        return new Layout(false, l, 15f, 5f);
    }

    /** Fn aliases cannot be added after construction (fields are final), so 61 builds them here. */
    private static void patchFn(List<KeyDef> keys, String label, String fnLabel, int fnUsage) {
        for (int i = 0; i < keys.size(); i++) {
            KeyDef k = keys.get(i);
            if (k.label.equals(label) && !k.hasFn()) {
                keys.set(i, new KeyDef(k.label, k.usage, k.modBit, k.flags, fnLabel, fnUsage)
                        .at(k.x, k.y, k.w));
                return;
            }
        }
    }
}
