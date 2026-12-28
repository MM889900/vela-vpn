package cn.ios3.vela;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.Service;
/** Build34: WireGuard VpnService previously had no foreground notification,
 *  so Android could kill it in background / on lock screen. */
public final class KeepAlive {
    private KeepAlive(){}
    public static void startForeground(Service s){
        try{
            NotificationManager nm=(NotificationManager)s.getSystemService("notification");
            if(nm!=null)nm.createNotificationChannel(new NotificationChannel("olvu-vpn","VPN 连接",NotificationManager.IMPORTANCE_LOW));
            Notification n=new Notification.Builder(s,"olvu-vpn")
                .setSmallIcon(android.R.drawable.ic_lock_lock)
                .setContentTitle("OLVU").setContentText("VPN 服务运行中").setOngoing(true).build();
            s.startForeground(32,n);
            Stability.log("wg foreground started");
        }catch(Throwable t){Stability.log("wg foreground failed "+t.getClass().getSimpleName());}
    }
}
