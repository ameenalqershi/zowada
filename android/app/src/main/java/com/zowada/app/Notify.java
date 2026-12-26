package com.zowada.app;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.os.Build;

/** Notifications on Android 7 to 15. Channels (Android 8+) are reached by reflection, so any SDK level can compile this. */
final class Notify {
    static final String ALERTS = "alerts", SHIFT = "shift";

    private Notify() {
    }

    static Notification.Builder builder(Context c, String channel, String title, String body) {
        NotificationManager nm = (NotificationManager) c.getSystemService(Context.NOTIFICATION_SERVICE);
        Notification.Builder b = null;
        if (Build.VERSION.SDK_INT >= 26) {
            try {
                boolean alert = ALERTS.equals(channel);
                Class<?> k = Class.forName("android.app.NotificationChannel");
                Object ch = k.getConstructor(String.class, CharSequence.class, int.class).newInstance(channel, c.getString(alert ? R.string.channel_alerts : R.string.channel_shift), alert ? 4 : 2);
                NotificationManager.class.getMethod("createNotificationChannel", k).invoke(nm, ch);
                b = Notification.Builder.class.getConstructor(Context.class, String.class).newInstance(c, channel);
            } catch (Exception e) {
                android.util.Log.w("Zowada", "Notification channel failed", e);
            }
        }
        if (b == null) b = new Notification.Builder(c).setPriority(ALERTS.equals(channel) ? Notification.PRIORITY_HIGH : Notification.PRIORITY_LOW);
        Intent i = new Intent(c, MainActivity.class).setFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        return b.setSmallIcon(R.drawable.ic_stat).setContentTitle(title).setContentText(body).setStyle(new Notification.BigTextStyle().bigText(body))
                .setContentIntent(PendingIntent.getActivity(c, 0, i, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE));
    }

    static void show(Context c, int id, String title, String body) {
        Notification n = builder(c, ALERTS, title, body).setAutoCancel(true).setDefaults(Notification.DEFAULT_ALL).build();
        ((NotificationManager) c.getSystemService(Context.NOTIFICATION_SERVICE)).notify(id, n);
    }
}
