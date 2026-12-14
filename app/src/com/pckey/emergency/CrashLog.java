package com.pckey.emergency;

import android.content.Context;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;

/** Writes the last uncaught exception to app-private storage for support. */
public final class CrashLog {
    private static final String FILE = "crash-last.txt";

    private CrashLog() {}

    public static void log(Context c, Throwable t) {
        if (c == null || t == null) return;
        try {
            ByteArrayOutputStream bos = new ByteArrayOutputStream();
            java.io.PrintWriter pw = new java.io.PrintWriter(
                    new java.io.OutputStreamWriter(bos, "UTF-8"));
            t.printStackTrace(pw);
            pw.flush();
            String head = new SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.US)
                    .format(new Date()) + "\n";
            byte[] body = bos.toString("UTF-8").getBytes("UTF-8");
            FileOutputStream fos = new FileOutputStream(new File(c.getFilesDir(), FILE));
            try {
                fos.write(head.getBytes("UTF-8"));
                fos.write(body);
            } finally {
                fos.close();
            }
        } catch (Throwable ignored) {
        }
    }

    public static String last(Context c) {
        if (c == null) return "";
        try {
            File f = new File(c.getFilesDir(), FILE);
            if (!f.exists()) return "";
            FileInputStream in = new FileInputStream(f);
            ByteArrayOutputStream bos = new ByteArrayOutputStream();
            try {
                byte[] buf = new byte[4096];
                int n;
                while ((n = in.read(buf)) > 0) bos.write(buf, 0, n);
            } finally {
                in.close();
            }
            return bos.toString("UTF-8");
        } catch (Throwable t) {
            return "";
        }
    }

    public static void clear(Context c) {
        try {
            new File(c.getFilesDir(), FILE).delete();
        } catch (Throwable ignored) {
        }
    }
}
