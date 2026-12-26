package com.zowada.app;

import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.location.Location;
import android.location.LocationListener;
import android.location.LocationManager;
import android.os.Bundle;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;

import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/**
 * Runs while the captain is on shift, with a visible notification. Sends the position every few seconds when moving
 * and once a minute when standing still, so the dispatcher knows the captain is there even with the screen off.
 */
public class LocationService extends Service implements LocationListener {
    static volatile String token;
    private String server;
    private Location last;
    private long sentAt;
    private LocationManager lm;
    private PowerManager.WakeLock lock;
    private final Handler main = new Handler(Looper.getMainLooper());
    private final ExecutorService net = Executors.newSingleThreadExecutor();
    private final Runnable beat = new Runnable() {
        @Override
        public void run() {
            if (last != null && System.currentTimeMillis() - sentAt > 50000) send(last);
            main.postDelayed(this, 60000);
        }
    };

    @Override
    public IBinder onBind(Intent i) {
        return null;
    }

    @Override
    @SuppressWarnings("MissingPermission")
    public int onStartCommand(Intent i, int flags, int id) {
        startForeground(77, Notify.builder(this, Notify.SHIFT, getString(R.string.shift_title), getString(R.string.shift_text)).setOngoing(true).build());
        if (i == null) {
            stopSelf();
            return START_NOT_STICKY;
        }
        server = i.getStringExtra("server");
        token = i.getStringExtra("token");
        if (lm != null) return START_NOT_STICKY;
        lm = (LocationManager) getSystemService(Context.LOCATION_SERVICE);
        for (String p : new String[]{LocationManager.GPS_PROVIDER, LocationManager.NETWORK_PROVIDER}) {
            try {
                lm.requestLocationUpdates(p, 5000, 0, this, Looper.getMainLooper());
                Location l = lm.getLastKnownLocation(p);
                if (l != null && (last == null || l.getTime() > last.getTime())) last = l;
            } catch (Exception ignored) {
                // provider missing or not permitted
            }
        }
        lock = ((PowerManager) getSystemService(Context.POWER_SERVICE)).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "zowada:shift");
        lock.acquire(12 * 60 * 60 * 1000L);
        main.post(beat);
        return START_NOT_STICKY;
    }

    @Override
    public void onLocationChanged(Location l) {
        // Ignore a rough network fix that arrives right after a good GPS one.
        if (last != null && l.getAccuracy() > last.getAccuracy() * 2.5f && l.getTime() - last.getTime() < 20000) return;
        boolean moved = last == null || l.distanceTo(last) > 8;
        last = l;
        if (moved && System.currentTimeMillis() - sentAt > 5000) send(l);
    }

    private void send(Location l) {
        sentAt = System.currentTimeMillis();
        final String body = "{\"lat\":" + l.getLatitude() + ",\"lng\":" + l.getLongitude() + "}";
        final String url = server + "/api/captain/location", auth = "Bearer " + token;
        net.execute(new Runnable() {
            @Override
            public void run() {
                HttpURLConnection c = null;
                try {
                    c = (HttpURLConnection) new URL(url).openConnection();
                    c.setRequestMethod("POST");
                    c.setConnectTimeout(8000);
                    c.setReadTimeout(8000);
                    c.setDoOutput(true);
                    c.setRequestProperty("Content-Type", "application/json");
                    c.setRequestProperty("Authorization", auth);
                    OutputStream o = c.getOutputStream();
                    o.write(body.getBytes("UTF-8"));
                    o.close();
                    c.getResponseCode();
                } catch (Exception ignored) {
                    // no signal: the next position will go out
                } finally {
                    if (c != null) c.disconnect();
                }
            }
        });
    }

    @Override
    public void onStatusChanged(String p, int s, Bundle b) {
    }

    @Override
    public void onProviderEnabled(String p) {
    }

    @Override
    public void onProviderDisabled(String p) {
    }

    @Override
    public void onDestroy() {
        main.removeCallbacks(beat);
        if (lm != null) lm.removeUpdates(this);
        if (lock != null && lock.isHeld()) lock.release();
        net.shutdown();
        super.onDestroy();
    }
}
