package com.zowada.app;

import android.Manifest;
import android.content.Context;
import android.content.Intent;
import android.location.Location;
import android.location.LocationListener;
import android.location.LocationManager;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.view.HapticFeedbackConstants;
import android.webkit.JavascriptInterface;

import org.json.JSONObject;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.net.HttpURLConnection;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InterfaceAddress;
import java.net.NetworkInterface;
import java.net.URL;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicReference;

/** What the screens can ask the phone to do. The matching TypeScript interface is in apps/shared/core.ts. */
public class Bridge {
    private final MainActivity a;
    private final Handler main = new Handler(Looper.getMainLooper());
    private String waitingLocate;
    private String[] waitingTrack;

    Bridge(MainActivity a) {
        this.a = a;
    }

    private void reply(String cb, String json) {
        if (cb.matches("[A-Za-z0-9_]+")) a.js("window." + cb + "&&window." + cb + "(" + json + ")");
    }

    @JavascriptInterface
    public void haptic() {
        main.post(new Runnable() {
            @Override
            public void run() {
                if (a.web != null) a.web.performHapticFeedback(HapticFeedbackConstants.VIRTUAL_KEY);
            }
        });
    }

    @JavascriptInterface
    public void setBars(final boolean dark) {
        main.post(new Runnable() {
            @Override
            public void run() {
                a.setLightBars(!dark);
            }
        });
    }

    @JavascriptInterface
    public void openUrl(final String url) {
        main.post(new Runnable() {
            @Override
            public void run() {
                a.open(url);
            }
        });
    }

    @JavascriptInterface
    public void notify(int id, String title, String body) {
        Notify.show(a, id, title, body);
    }

    @JavascriptInterface
    public void askNotifications() {
        if (Build.VERSION.SDK_INT >= 33 && a.checkSelfPermission("android.permission.POST_NOTIFICATIONS") != 0)
            a.requestPermissions(new String[]{"android.permission.POST_NOTIFICATIONS"}, MainActivity.REQ_NOTIFY);
    }

    // ---------- location ----------

    @JavascriptInterface
    public void locate(final String cb) {
        main.post(new Runnable() {
            @Override
            public void run() {
                if (a.hasLocation()) findOnce(cb);
                else {
                    waitingLocate = cb;
                    askLocation();
                }
            }
        });
    }

    private void askLocation() {
        a.requestPermissions(new String[]{Manifest.permission.ACCESS_FINE_LOCATION, Manifest.permission.ACCESS_COARSE_LOCATION}, MainActivity.REQ_LOCATION);
    }

    void onLocationPermission(boolean ok) {
        String cb = waitingLocate;
        String[] t = waitingTrack;
        waitingLocate = null;
        waitingTrack = null;
        if (cb != null) {
            if (ok) findOnce(cb);
            else reply(cb, "null");
        }
        if (t != null && ok) track(t[0], t[1]);
    }

    @SuppressWarnings("MissingPermission")
    private void findOnce(final String cb) {
        final LocationManager lm = (LocationManager) a.getSystemService(Context.LOCATION_SERVICE);
        Location best = null;
        List<String> on = new ArrayList<String>();
        for (String p : new String[]{LocationManager.GPS_PROVIDER, LocationManager.NETWORK_PROVIDER}) {
            try {
                if (!lm.isProviderEnabled(p)) continue;
                Location l = lm.getLastKnownLocation(p);
                on.add(p);
                if (l != null && (best == null || l.getTime() > best.getTime())) best = l;
            } catch (Exception ignored) {
                // this phone has no such provider, or only coarse access was given
            }
        }
        if (best != null && System.currentTimeMillis() - best.getTime() < 120000) {
            reply(cb, point(best));
            return;
        }
        if (on.isEmpty()) {
            reply(cb, "null");
            return;
        }
        final Location old = best;
        final boolean[] done = {false};
        final LocationListener[] self = new LocationListener[1];
        self[0] = new LocationListener() {
            @Override
            public void onLocationChanged(Location l) {
                if (done[0]) return;
                done[0] = true;
                lm.removeUpdates(self[0]);
                reply(cb, point(l));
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
        };
        for (String p : on) {
            try {
                lm.requestLocationUpdates(p, 0, 0, self[0], Looper.getMainLooper());
            } catch (Exception ignored) {
                // try the next provider
            }
        }
        main.postDelayed(new Runnable() {
            @Override
            public void run() {
                if (done[0]) return;
                done[0] = true;
                lm.removeUpdates(self[0]);
                reply(cb, old == null ? "null" : point(old));
            }
        }, 15000);
    }

    private static String point(Location l) {
        return "{\"lat\":" + l.getLatitude() + ",\"lng\":" + l.getLongitude() + "}";
    }

    @JavascriptInterface
    public void startTracking(final String server, final String token) {
        main.post(new Runnable() {
            @Override
            public void run() {
                if (a.hasLocation()) track(server, token);
                else {
                    waitingTrack = new String[]{server, token};
                    askLocation();
                }
            }
        });
    }

    private void track(String server, String token) {
        Intent i = new Intent(a, LocationService.class).putExtra("server", server).putExtra("token", token);
        try {
            if (Build.VERSION.SDK_INT >= 26) Context.class.getMethod("startForegroundService", Intent.class).invoke(a, i);
            else a.startService(i);
        } catch (Exception e) {
            android.util.Log.w("Zowada", "Location service did not start", e);
        }
    }

    @JavascriptInterface
    public void updateToken(String token) {
        LocationService.token = token;
    }

    @JavascriptInterface
    public void stopTracking() {
        a.stopService(new Intent(a, LocationService.class));
    }

    // ---------- finding the server on the local network ----------

    @JavascriptInterface
    public void discover(final int port, final String cb) {
        new Thread(new Runnable() {
            @Override
            public void run() {
                String f = search(port);
                reply(cb, f == null ? "null" : JSONObject.quote(f));
            }
        }).start();
    }

    private String search(final int port) {
        List<String> hosts = new ArrayList<String>();
        hosts.add("10.0.2.2"); // the computer, seen from the Android emulator
        try {
            for (NetworkInterface n : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                if (!n.isUp() || n.isLoopback()) continue;
                for (InterfaceAddress ia : n.getInterfaceAddresses()) {
                    InetAddress ip = ia.getAddress();
                    if (!(ip instanceof Inet4Address) || !ip.isSiteLocalAddress()) continue;
                    String s = ip.getHostAddress();
                    String base = s.substring(0, s.lastIndexOf('.') + 1);
                    for (int i = 1; i < 255; i++) if (!hosts.contains(base + i)) hosts.add(base + i);
                }
            }
        } catch (Exception ignored) {
            // no network: only the emulator address is tried
        }
        final AtomicReference<String> found = new AtomicReference<String>();
        ExecutorService pool = Executors.newFixedThreadPool(48);
        for (final String h : hosts) {
            pool.execute(new Runnable() {
                @Override
                public void run() {
                    if (found.get() == null && isServer("http://" + h + ":" + port)) found.compareAndSet(null, "http://" + h + ":" + port);
                }
            });
        }
        pool.shutdown();
        try {
            for (int i = 0; i < 130 && found.get() == null; i++) if (pool.awaitTermination(100, TimeUnit.MILLISECONDS)) break;
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
        pool.shutdownNow();
        return found.get();
    }

    private static boolean isServer(String url) {
        HttpURLConnection c = null;
        try {
            c = (HttpURLConnection) new URL(url + "/api/health").openConnection();
            c.setConnectTimeout(900);
            c.setReadTimeout(2500);
            BufferedReader r = new BufferedReader(new InputStreamReader(c.getInputStream(), "UTF-8"));
            String line = r.readLine();
            r.close();
            return line != null && line.contains("\"app\":\"zowada\"");
        } catch (Exception e) {
            return false;
        } finally {
            if (c != null) c.disconnect();
        }
    }

    // ---------- app ----------

    @JavascriptInterface
    public void exit() {
        main.post(new Runnable() {
            @Override
            public void run() {
                a.moveTaskToBack(true);
            }
        });
    }

    @JavascriptInterface
    public String version() {
        try {
            return a.getPackageManager().getPackageInfo(a.getPackageName(), 0).versionName;
        } catch (Exception e) {
            return "";
        }
    }
}
