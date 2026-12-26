package com.zowada.app;

import android.Manifest;
import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.ContentValues;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.MediaStore;
import android.view.View;
import android.view.Window;
import android.view.WindowInsets;
import android.view.WindowManager;
import android.webkit.MimeTypeMap;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.ValueCallback;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;

import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.HashMap;
import java.util.Locale;
import java.util.Map;

/**
 * Hosts the packaged screens. They are served from inside the APK at http://localhost/ (a request that never
 * reaches the network), so the app opens instantly and works offline until it needs the server.
 */
public class MainActivity extends Activity {
    static final int REQ_LOCATION = 11, REQ_NOTIFY = 12, REQ_FILE = 13;
    static final String ORIGIN = "http://localhost/";

    WebView web;
    private FrameLayout root;
    private Bridge bridge;
    private ValueCallback<Uri[]> fileCallback;
    private Uri photo;
    private int insetTop, insetBottom;

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        Window w = getWindow();
        w.addFlags(WindowManager.LayoutParams.FLAG_DRAWS_SYSTEM_BAR_BACKGROUNDS);
        w.setStatusBarColor(Color.TRANSPARENT);
        w.setNavigationBarColor(Color.TRANSPARENT);
        root = new FrameLayout(this);
        setContentView(root);
        setLightBars(getPackageName().endsWith("customer"));
        root.setOnApplyWindowInsetsListener(new View.OnApplyWindowInsetsListener() {
            @Override
            public WindowInsets onApplyWindowInsets(View v, WindowInsets in) {
                applyInsets(in);
                return in;
            }
        });
        createWeb();
    }

    /** Draws behind the system bars and tells the page how much room to leave; the keyboard shrinks the page instead. */
    private void applyInsets(WindowInsets in) {
        float d = getResources().getDisplayMetrics().density;
        int bottom = in.getSystemWindowInsetBottom();
        boolean keyboard = bottom > 130 * d;
        root.setPadding(0, 0, 0, keyboard ? bottom : 0);
        insetTop = Math.round(in.getSystemWindowInsetTop() / d);
        insetBottom = keyboard ? 0 : Math.round(bottom / d);
        pushInsets();
    }

    private void pushInsets() {
        js("(function(s){s.setProperty('--sat','" + insetTop + "px');s.setProperty('--sab','" + insetBottom + "px')})(document.documentElement.style)");
    }

    void setLightBars(boolean light) {
        int f = View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION;
        if (light) {
            f |= View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR;
            if (Build.VERSION.SDK_INT >= 26) f |= 0x10; // SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR
        }
        getWindow().getDecorView().setSystemUiVisibility(f);
    }

    private void createWeb() {
        web = new WebView(this);
        web.setBackgroundColor(Color.TRANSPARENT);
        web.setOverScrollMode(View.OVER_SCROLL_NEVER);
        web.setVerticalScrollBarEnabled(false);
        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(true);
        s.setTextZoom(100);
        s.setMediaPlaybackRequiresUserGesture(false);
        bridge = new Bridge(this);
        web.addJavascriptInterface(bridge, "ZowadaNative");
        web.setWebViewClient(new Client());
        web.setWebChromeClient(new WebChromeClient() {
            @Override
            public boolean onShowFileChooser(WebView v, ValueCallback<Uri[]> cb, FileChooserParams p) {
                if (fileCallback != null) fileCallback.onReceiveValue(null);
                fileCallback = cb;
                Intent i = new Intent(Intent.ACTION_GET_CONTENT);
                i.addCategory(Intent.CATEGORY_OPENABLE);
                i.setType("image/*");
                i.putExtra(Intent.EXTRA_ALLOW_MULTIPLE, p.getMode() == FileChooserParams.MODE_OPEN_MULTIPLE);
                Intent choose = Intent.createChooser(i, getString(R.string.pick_photo));
                photo = newPhoto();
                if (photo != null) {
                    Intent cam = new Intent(MediaStore.ACTION_IMAGE_CAPTURE).putExtra(MediaStore.EXTRA_OUTPUT, photo)
                            .addFlags(Intent.FLAG_GRANT_WRITE_URI_PERMISSION | Intent.FLAG_GRANT_READ_URI_PERMISSION);
                    choose.putExtra(Intent.EXTRA_INITIAL_INTENTS, new Intent[]{cam});
                }
                try {
                    startActivityForResult(choose, REQ_FILE);
                } catch (ActivityNotFoundException e) {
                    fileCallback = null;
                    return false;
                }
                return true;
            }
        });
        root.addView(web, new FrameLayout.LayoutParams(-1, -1));
        web.loadUrl(ORIGIN + "index.html");
    }

    /** A place in the gallery for the camera to write to. Android 10+ needs no storage permission for this. */
    private Uri newPhoto() {
        if (Build.VERSION.SDK_INT < 29) return null;
        try {
            ContentValues v = new ContentValues();
            v.put(MediaStore.Images.Media.DISPLAY_NAME, "zowada-" + System.currentTimeMillis() + ".jpg");
            v.put(MediaStore.Images.Media.MIME_TYPE, "image/jpeg");
            return getContentResolver().insert(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, v);
        } catch (Exception e) {
            return null;
        }
    }

    private class Client extends WebViewClient {
        @Override
        public WebResourceResponse shouldInterceptRequest(WebView v, WebResourceRequest r) {
            Uri u = r.getUrl();
            if (!"http".equals(u.getScheme()) || !"localhost".equals(u.getHost()) || u.getPort() != -1) return null;
            String path = u.getPath() == null || u.getPath().equals("/") ? "/index.html" : u.getPath();
            Map<String, String> h = new HashMap<String, String>();
            h.put("Cache-Control", path.startsWith("/assets/") ? "max-age=31536000" : "no-cache");
            try {
                InputStream in = getAssets().open("www" + path);
                return new WebResourceResponse(mime(path), isText(path) ? "utf-8" : null, 200, "OK", h, in);
            } catch (IOException e) {
                return new WebResourceResponse("text/plain", "utf-8", 404, "Not Found", h, new ByteArrayInputStream(new byte[0]));
            }
        }

        // No @Override: this signature is newer than the SDK used by build-apk.sh.
        public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest r) {
            if (r.getUrl().toString().startsWith(ORIGIN)) return false;
            open(r.getUrl().toString()); // nothing but the packaged page may run next to the bridge
            return true;
        }

        @Override
        public void onPageFinished(WebView v, String url) {
            pushInsets();
        }

        /** Android may kill the page to free memory; start it again instead of closing the app (Android 8+; no @Override, as above). */
        public boolean onRenderProcessGone(WebView v, RenderProcessGoneDetail d) {
            root.removeView(v);
            v.destroy();
            createWeb();
            return true;
        }
    }

    private static boolean isText(String p) {
        return p.endsWith(".html") || p.endsWith(".js") || p.endsWith(".css") || p.endsWith(".svg") || p.endsWith(".json");
    }

    private static String mime(String p) {
        if (p.endsWith(".js")) return "text/javascript";
        if (p.endsWith(".css")) return "text/css";
        if (p.endsWith(".svg")) return "image/svg+xml";
        if (p.endsWith(".woff2")) return "font/woff2";
        if (p.endsWith(".woff")) return "font/woff";
        if (p.endsWith(".webp")) return "image/webp";
        String m = MimeTypeMap.getSingleton().getMimeTypeFromExtension(p.substring(p.lastIndexOf('.') + 1).toLowerCase(Locale.US));
        return m == null ? "application/octet-stream" : m;
    }

    void js(final String code) {
        runOnUiThread(new Runnable() {
            @Override
            public void run() {
                if (web != null) web.evaluateJavascript(code, null);
            }
        });
    }

    /** Only links that make sense outside the app are handed to the system. */
    void open(String url) {
        Uri u = Uri.parse(url);
        String s = u.getScheme();
        if (!("tel".equals(s) || "geo".equals(s) || "https".equals(s) || "http".equals(s) || "mailto".equals(s))) return;
        try {
            startActivity(new Intent("tel".equals(s) ? Intent.ACTION_DIAL : Intent.ACTION_VIEW, u).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
        } catch (ActivityNotFoundException e) {
            if ("geo".equals(s)) {
                String q = u.getSchemeSpecificPart().split("\\?")[0];
                open("https://www.google.com/maps/dir/?api=1&destination=" + q);
            }
        }
    }

    boolean hasLocation() {
        return checkSelfPermission(Manifest.permission.ACCESS_FINE_LOCATION) == PackageManager.PERMISSION_GRANTED
                || checkSelfPermission(Manifest.permission.ACCESS_COARSE_LOCATION) == PackageManager.PERMISSION_GRANTED;
    }

    @Override
    public void onRequestPermissionsResult(int code, String[] p, int[] r) {
        if (code == REQ_LOCATION) bridge.onLocationPermission(hasLocation());
    }

    @Override
    protected void onActivityResult(int code, int result, Intent data) {
        if (code == REQ_FILE && fileCallback != null) {
            Uri[] got = null;
            boolean fromGallery = data != null && (data.getClipData() != null || data.getData() != null);
            if (result == RESULT_OK && fromGallery && data.getClipData() != null) {
                got = new Uri[data.getClipData().getItemCount()];
                for (int i = 0; i < got.length; i++) got[i] = data.getClipData().getItemAt(i).getUri();
            } else if (result == RESULT_OK && fromGallery) {
                got = new Uri[]{data.getData()};
            } else if (result == RESULT_OK && photo != null) {
                got = new Uri[]{photo};
            }
            // The camera was offered but not used: remove the empty entry made for it.
            if (photo != null && (got == null || !got[0].equals(photo))) {
                try {
                    getContentResolver().delete(photo, null, null);
                } catch (Exception ignored) {
                    // nothing was stored
                }
            }
            photo = null;
            fileCallback.onReceiveValue(got);
            fileCallback = null;
        }
    }

    @Override
    public void onBackPressed() {
        js("window.__back?window.__back():ZowadaNative.exit()");
    }

    @Override
    protected void onDestroy() {
        if (web != null) {
            root.removeView(web);
            web.destroy();
            web = null;
        }
        super.onDestroy();
    }
}
