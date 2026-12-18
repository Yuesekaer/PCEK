package com.yuesekaer.pcek;

import android.content.Context;
import android.content.SharedPreferences;

/** Persisted user preferences. */
public final class AppPrefs {
    private static final String FILE = "pckey_prefs";
    private static AppPrefs instance;

    private final SharedPreferences sp;

    private AppPrefs(Context c) {
        sp = c.getApplicationContext().getSharedPreferences(FILE, Context.MODE_PRIVATE);
    }

    public static synchronized AppPrefs get(Context c) {
        if (instance == null) instance = new AppPrefs(c);
        return instance;
    }

    public boolean layout87() { return sp.getBoolean("layout87", true); }
    public void setLayout87(boolean v) { sp.edit().putBoolean("layout87", v).apply(); }

    public boolean darkTheme() { return sp.getBoolean("dark_theme", false); }
    public void setDarkTheme(boolean v) { sp.edit().putBoolean("dark_theme", v).apply(); }

    public boolean haptics() { return sp.getBoolean("haptics", true); }
    public void setHaptics(boolean v) { sp.edit().putBoolean("haptics", v).apply(); }

    /** 1..4 */
    public int hapticStrength() { return sp.getInt("haptic_strength", 2); }
    public void setHapticStrength(int v) { sp.edit().putInt("haptic_strength", v).apply(); }

    public boolean sound() { return sp.getBoolean("sound", false); }
    public void setSound(boolean v) { sp.edit().putBoolean("sound", v).apply(); }

    public boolean oneShot() { return sp.getBoolean("oneshot", true); }
    public void setOneShot(boolean v) { sp.edit().putBoolean("oneshot", v).apply(); }

    public boolean keepScreenOn() { return sp.getBoolean("keep_on", true); }
    public void setKeepScreenOn(boolean v) { sp.edit().putBoolean("keep_on", v).apply(); }

    public boolean flip180() { return sp.getBoolean("flip180", false); }
    public void setFlip180(boolean v) { sp.edit().putBoolean("flip180", v).apply(); }

    public int edgeGuardDp() { return sp.getInt("edge_guard", 6); }
    public void setEdgeGuardDp(int v) { sp.edit().putInt("edge_guard", v).apply(); }

    public String netHost() { return sp.getString("net_host", ""); }
    public void setNetHost(String v) { sp.edit().putString("net_host", v).apply(); }

    public int netPort() { return sp.getInt("net_port", 9090); }
    public void setNetPort(int v) { sp.edit().putInt("net_port", v).apply(); }

    public String netToken() { return sp.getString("net_token", ""); }
    public void setNetToken(String v) { sp.edit().putString("net_token", v).apply(); }

    public int adbPort() { return sp.getInt("adb_port", 58400); }
    public void setAdbPort(int v) { sp.edit().putInt("adb_port", v).apply(); }

    public String lastChannel() { return sp.getString("last_channel", "bt"); }
    public void setLastChannel(String v) { sp.edit().putString("last_channel", v).apply(); }

    public String btAddress() { return sp.getString("bt_addr", ""); }
    public void setBtAddress(String v) { sp.edit().putString("bt_addr", v).apply(); }

    public boolean btDisabled() { return sp.getBoolean("bt_disabled", false); }
    public void setBtDisabled(boolean v) { sp.edit().putBoolean("bt_disabled", v).apply(); }

    public boolean btPermissionAsked() { return sp.getBoolean("bt_perm_asked", false); }
    public void setBtPermissionAsked(boolean v) { sp.edit().putBoolean("bt_perm_asked", v).apply(); }

    public String btOriginalName() { return sp.getString("bt_original_name", ""); }
    public void setBtOriginalName(String v) { sp.edit().putString("bt_original_name", v).apply(); }

    public String btPendingAddress() { return sp.getString("bt_pending_addr", ""); }
    public void setBtPendingAddress(String v) { sp.edit().putString("bt_pending_addr", v).apply(); }
}
