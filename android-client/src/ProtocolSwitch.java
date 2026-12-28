package cn.ios3.vela;

import android.app.Activity;
import android.content.DialogInterface;
import android.content.SharedPreferences;
import android.os.Looper;
import android.widget.Button;
import com.wireguard.android.backend.Tunnel;
import java.io.File;
import java.io.FileWriter;
import java.io.IOException;
import java.io.PrintWriter;
import java.io.StringWriter;
import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;
import java.util.concurrent.Callable;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;

/**
 * Serializes protocol changes across the two Android VpnService implementations.
 * A new core is never started until the old service has reached onDestroy.
 */
public final class ProtocolSwitch {
    private static final AtomicBoolean SWITCHING = new AtomicBoolean(false);
    private static final AtomicBoolean CRASH_LOG_INSTALLED = new AtomicBoolean(false);
    private static volatile boolean wgServiceAlive;
    private static volatile boolean proxyServiceAlive;

    private ProtocolSwitch() {}

    public static boolean isSwitching() {
        return SWITCHING.get();
    }

    public static void wgService(boolean alive) {
        wgServiceAlive = alive;
        Stability.log("wg service " + (alive ? "created" : "destroyed"));
    }

    public static void proxyService(boolean alive) {
        proxyServiceAlive = alive;
        Stability.log("proxy service " + (alive ? "created" : "destroyed"));
    }

    public static boolean wgAlive() {
        return wgServiceAlive;
    }

    public static boolean proxyAlive() {
        return proxyServiceAlive;
    }

    public static void installCrashLog(final Activity activity) {
        if (!CRASH_LOG_INSTALLED.compareAndSet(false, true)) return;
        final Thread.UncaughtExceptionHandler previous =
                Thread.getDefaultUncaughtExceptionHandler();
        Thread.setDefaultUncaughtExceptionHandler(new Thread.UncaughtExceptionHandler() {
            @Override public void uncaughtException(Thread thread, Throwable error) {
                try {
                    StringWriter sw = new StringWriter();
                    error.printStackTrace(new PrintWriter(sw));
                    String trace = sw.toString();
                    if (trace.length() > 12000) trace = trace.substring(0, 12000);
                    File file = new File(activity.getFilesDir(), "olvu-crash.log");
                    FileWriter writer = new FileWriter(file, false);
                    writer.write(new SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.ROOT)
                            .format(new Date()));
                    writer.write("\nthread=" + thread.getName() + "\n");
                    writer.write(trace);
                    writer.close();
                    String top = "";
                    StackTraceElement[] frames = error.getStackTrace();
                    if (frames.length > 0) top = frames[0].toString();
                    activity.getSharedPreferences("health", 0).edit()
                            .putString("lastCrash", error.getClass().getName() + " @ " + top)
                            .apply();
                } catch (Throwable ignored) {
                    // Never mask the original crash while recording it.
                }
                if (previous != null) previous.uncaughtException(thread, error);
            }
        });
    }

    /** Called by OlvuVpn.halt() after stopSelf(); waits off the main thread. */
    public static void awaitProxyStopped() {
        if (Looper.myLooper() == Looper.getMainLooper()) return;
        long deadline = System.currentTimeMillis() + 5000L;
        while (proxyServiceAlive && System.currentTimeMillis() < deadline) sleep(50L);
    }

    /** Last-resort guard immediately before the sing-box core is launched. */
    public static void beforeProxyLaunch() throws Exception {
        Stability.cancelProbes();
        if (OlvuVpn.alive()) OlvuVpn.halt();
        long deadline = System.currentTimeMillis() + 8000L;
        while ((proxyServiceAlive || OlvuVpn.alive())
                && System.currentTimeMillis() < deadline) sleep(50L);
        if (proxyServiceAlive || OlvuVpn.alive()) {
            throw new IOException("旧协议尚未完全释放");
        }
        // Android permits one active VPN. Do not establish the proxy TUN while
        // the WireGuard service is still being destroyed.
        deadline = System.currentTimeMillis() + 8000L;
        while (wgServiceAlive && System.currentTimeMillis() < deadline) sleep(50L);
        if (wgServiceAlive) throw new IOException("WireGuard 尚未完全释放");
    }

    /**
     * Called before every auto/manual candidate. This also cleans up a failed
     * candidate before fallback, instead of overlapping two native cores.
     */
    public static void beforeCandidate(MainActivity activity, int candidate) throws Exception {
        Stability.cancelProbes();
        activity.stop();
        waitReleased(activity, 8000L);
        Stability.log("candidate " + candidate + " old core released");
    }

    public static void switchProtocol(final MainActivity activity,
                                      final SharedPreferences prefs,
                                      final Button button,
                                      final String[] labels,
                                      final int target,
                                      DialogInterface dialog) {
        if (dialog != null) dialog.dismiss();
        if (target == activity.protocol) return;
        if (activity.busy) {
            activity.note("正在处理，请稍候再切换协议");
            return;
        }
        if (!SWITCHING.compareAndSet(false, true)) {
            activity.note("正在切换协议，请勿重复操作");
            return;
        }
        ConnState.beginSwitch();
        button.setEnabled(false);
        activity.note("正在切换协议…");
        Thread worker = new Thread(new Runnable() {
            @Override public void run() {
                doSwitch(activity, prefs, button, labels, target);
            }
        }, "olvu-protocol-switch");
        worker.setDaemon(true);
        worker.start();
    }

    private static void doSwitch(final MainActivity activity,
                                 final SharedPreferences prefs,
                                 final Button button,
                                 final String[] labels,
                                 final int target) {
        final int old = activity.protocol;
        boolean wasConnected = activity.up || activity.waitingRetry
                || activity.running != 0 || OlvuVpn.alive() || proxyServiceAlive
                || wgServiceAlive
                || activity.backend.getState(activity) == Tunnel.State.UP;
        try {
            log(activity, "switch " + old + "->" + target + " connected=" + wasConnected);
            activity.cancelRetry();
            Stability.cancelProbes();
            if (wasConnected) {
                setBusy(activity, true);
                activity.note("正在切换协议…");
                stopSerial(activity);
            }
            setProtocol(activity, prefs, button, labels, target);
            if (wasConnected) {
                setBusy(activity, false);
                activity.note("正在切换协议…");
                callConnect(activity);
                if (!waitConnect(activity, 60000L)) {
                    throw new IOException("新协议连接失败");
                }
                activity.note("协议切换成功");
            } else {
                activity.note("");
            }
            log(activity, "switch " + old + "->" + target + " ok");
        } catch (Throwable failure) {
            log(activity, "switch " + old + "->" + target + " failed "
                    + failure.getClass().getSimpleName());
            Stability.log("protocol switch failed " + old + "->" + target);
            if (wasConnected) {
                restore(activity, prefs, button, labels, old);
            } else {
                setProtocol(activity, prefs, button, labels, old);
                activity.note("协议切换失败，已保留原协议");
            }
        } finally {
            setBusy(activity, false);
            SWITCHING.set(false);
            ConnState.endSwitch(activity.up && activity.running != 0);
            activity.runOnUiThread(new Runnable() {
                @Override public void run() {
                    button.setEnabled(true);
                    if (!activity.closed) activity.render();
                }
            });
        }
    }

    private static void restore(MainActivity activity, SharedPreferences prefs,
                                Button button, String[] labels, int old) {
        try {
            activity.cancelRetry();
            Stability.cancelProbes();
            setBusy(activity, true);
            activity.note("切换失败，正在恢复原协议…");
            stopSerial(activity);
            setProtocol(activity, prefs, button, labels, old);
            setBusy(activity, false);
            callConnect(activity);
            if (waitConnect(activity, 60000L)) {
                activity.note("新协议不可用，已恢复原协议");
                log(activity, "restore " + old + " ok");
            } else {
                activity.note("协议切换失败，恢复原协议也未成功，请手动重连");
                log(activity, "restore " + old + " failed");
            }
        } catch (Throwable restoreFailure) {
            log(activity, "restore " + old + " error "
                    + restoreFailure.getClass().getSimpleName());
            setProtocol(activity, prefs, button, labels, old);
            activity.note("协议切换失败，请手动重连");
        }
    }

    /** Stop on MainActivity.io so monitor check() cannot race the switch. */
    private static void stopSerial(final MainActivity activity) throws Exception {
        Future<Void> stopped = MainActivity.io.submit(new Callable<Void>() {
            @Override public Void call() throws Exception {
                activity.stop();
                waitReleased(activity, 10000L);
                return null;
            }
        });
        try {
            stopped.get(15L, TimeUnit.SECONDS);
        } catch (Exception e) {
            stopped.cancel(true);
            throw new IOException("旧协议停止失败", e);
        }
    }

    private static void waitReleased(MainActivity activity, long timeoutMs) throws Exception {
        long deadline = System.currentTimeMillis() + timeoutMs;
        while (System.currentTimeMillis() < deadline) {
            boolean backendDown = activity.backend.getState(activity) == Tunnel.State.DOWN;
            if (backendDown && !wgServiceAlive && !proxyServiceAlive && !OlvuVpn.alive()) {
                activity.up = false;
                activity.ready = false;
                activity.running = 0;
                return;
            }
            sleep(50L);
        }
        throw new IOException("旧协议释放超时");
    }

    private static boolean waitConnect(MainActivity activity, long timeoutMs) {
        long deadline = System.currentTimeMillis() + timeoutMs;
        boolean sawBusy = false;
        while (System.currentTimeMillis() < deadline) {
            if (activity.closed) return false;
            if (activity.busy) sawBusy = true;
            if (activity.up && activity.running != 0 && !activity.busy) return true;
            if (activity.waitingRetry) return false;
            if (sawBusy && !activity.busy && !activity.up) return false;
            sleep(200L);
        }
        return activity.up && activity.running != 0;
    }

    private static void callConnect(final MainActivity activity) throws Exception {
        final CountDownLatch latch = new CountDownLatch(1);
        final Throwable[] error = new Throwable[1];
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try {
                    activity.connect();
                } catch (Throwable t) {
                    error[0] = t;
                } finally {
                    latch.countDown();
                }
            }
        });
        if (!latch.await(10L, TimeUnit.SECONDS)) throw new IOException("连接请求超时");
        if (error[0] != null) throw new IOException("连接请求失败", error[0]);
    }

    private static void setProtocol(final MainActivity activity,
                                    final SharedPreferences prefs,
                                    final Button button,
                                    final String[] labels,
                                    final int protocol) {
        activity.protocol = protocol;
        prefs.edit().putInt("protocol", protocol).apply();
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                if (protocol >= 0 && protocol < labels.length) {
                    button.setText(labels[protocol]);
                }
                if (!activity.closed) activity.render();
            }
        });
    }

    private static void setBusy(final MainActivity activity, boolean busy) {
        activity.busy = busy;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                if (!activity.closed) activity.render();
            }
        });
    }

    private static void sleep(long ms) {
        try {
            Thread.sleep(ms);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }

    private static synchronized void log(Activity activity, String event) {
        Stability.log(event);
        try {
            FileWriter writer = new FileWriter(
                    new File(activity.getFilesDir(), "olvu-switch.log"), true);
            writer.write(new SimpleDateFormat("MM-dd HH:mm:ss", Locale.ROOT)
                    .format(new Date()));
            writer.write(" " + event + "\n");
            writer.close();
        } catch (Throwable ignored) {
        }
    }
}
