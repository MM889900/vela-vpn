package cn.ios3.vela;

import static java.nio.charset.StandardCharsets.UTF_8;

import android.app.*;
import android.content.*;
import android.net.VpnService;
import android.os.*;
import android.text.InputType;
import android.view.*;
import android.widget.*;
import com.wireguard.android.backend.*;
import com.wireguard.config.Config;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.*;
import org.json.*;

// All portal requests and tunnel transitions are serialized off the main thread.
public final class MainActivity extends Activity implements Tunnel {
  final ScheduledExecutorService io = Executors.newSingleThreadScheduledExecutor();
  final CookieManager cookies = new CookieManager(null, CookiePolicy.ACCEPT_ORIGINAL_SERVER);
  GoBackend backend;
  LinearLayout box, login, home;
  EditText site, email, password;
  TextView message, plan;
  Spinner nodes;
  Button power, refresh, logout, submit;
  String origin, deviceName, nodeId, revision, serverKey;
  int device;
  JSONObject account;
  long started, verified, expires;
  volatile boolean up, closed;
  boolean busy;

  int dp(int n) {
    return Math.round(n * getResources().getDisplayMetrics().density);
  }

  <T extends View> T add(LinearLayout parent, T v) {
    parent.addView(v, -1, -2);
    v.setPadding(dp(14), dp(13), dp(14), dp(13));
    return v;
  }

  TextView title(LinearLayout parent, String s, int size) {
    TextView t = add(parent, new TextView(this));
    t.setTextColor(0xff103c33);
    t.setTextSize(size);
    t.setText(s);
    return t;
  }

  EditText input(String hint, int type) {
    EditText e = add(login, new EditText(this));
    e.setHint(hint);
    e.setSingleLine();
    e.setInputType(type);
    return e;
  }

  Button button(LinearLayout p, String label, Runnable action) {
    Button b = add(p, new Button(this));
    b.setText(label);
    b.setBackgroundTintList(android.content.res.ColorStateList.valueOf(0xff08765d));
    b.setTextColor(-1);
    b.setOnClickListener(v -> action.run());
    return b;
  }

  void ui(Runnable action) {
    runOnUiThread(
        () -> {
          if (!closed) action.run();
        });
  }

  void note(String s) {
    ui(() -> message.setText(s));
  }

  void render() {
    power.setText(up ? "断开连接" : "连接所选节点");
    nodes.setEnabled(!busy && !up);
    refresh.setEnabled(!busy && !up);
    power.setEnabled(!busy && (up || nodes.getCount() > 0));
    logout.setEnabled(!busy);
    submit.setEnabled(!busy);
  }

  interface Task {
    void run() throws Exception;
  }

  void task(Task t) {
    if (busy) return;
    busy = true;
    render();
    note("正在处理…");
    io.execute(
        () -> {
          try {
            t.run();
          } catch (Exception e) {
            note(e instanceof Refused ? e.getMessage() : "请求失败，请检查网络、节点和平台地址");
          } finally {
            ui(
                () -> {
                  busy = false;
                  render();
                });
          }
        });
  }

  public void onCreate(Bundle b) {
    super.onCreate(b);
    getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
    backend = new GoBackend(getApplicationContext());
    SharedPreferences prefs = getSharedPreferences("device", MODE_PRIVATE);
    deviceName = prefs.getString("name", "Android-" + UUID.randomUUID().toString().substring(0, 8));
    prefs.edit().putString("name", deviceName).apply();
    ScrollView root = new ScrollView(this);
    box = new LinearLayout(this);
    box.setOrientation(1);
    box.setPadding(dp(12), dp(46), dp(12), dp(40));
    root.addView(box);
    setContentView(root);
    title(box, "帆行 Vela", 29);
    title(box, "ANDROID     /     WIREGUARD", 12);
    login = add(box, new LinearLayout(this));
    login.setOrientation(1);
    site = input("HTTPS 平台", InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI);
    site.setText("https://ios3.cn");
    email = input("邮箱", 33);
    password = input("密码", 129);
    password.setSaveEnabled(false);
    submit = button(login, "登录", this::signIn);
    home = add(box, new LinearLayout(this));
    home.setOrientation(1);
    home.setVisibility(View.GONE);
    plan = title(home, "", 18);
    title(home, "选择节点", 14);
    nodes = add(home, new Spinner(this));
    power =
        button(
            home,
            "连接",
            () -> {
              if (up) {
                task(
                    () -> {
                      stop();
                      note("已断开");
                    });
                return;
              }
              Intent consent = VpnService.prepare(this);
              if (consent != null) startActivityForResult(consent, 7);
              else connect();
            });
    refresh = button(home, "刷新套餐和节点", () -> task(this::load));
    logout =
        button(
            home,
            "退出登录",
            () ->
                task(
                    () -> {
                      stop();
                      try {
                        request("auth/logout", new JSONObject());
                      } catch (Exception ignored) {
                      }
                      cookies.getCookieStore().removeAll();
                      account = null;
                      ui(
                          () -> {
                            home.setVisibility(View.GONE);
                            login.setVisibility(View.VISIBLE);
                            note("本机已退出");
                          });
                    }));
    message = title(box, "密码仅用于登录。首次连接需允许系统 VPN 权限。", 15);
    title(box, "使用期间流量由所选节点转发。关闭页面会尝试断开。", 12);
    io.scheduleWithFixedDelay(this::check, 3, 5, TimeUnit.SECONDS);
  }

  protected void onActivityResult(int c, int r, Intent data) {
    super.onActivityResult(c, r, data);
    if (c == 7 && r == RESULT_OK) connect();
    else note("未授权 VPN");
  }

  static final class Refused extends Exception {
    Refused(String s) {
      super(s);
    }
  }

  JSONObject request(String path, JSONObject data) throws Exception {
    URI uri = URI.create(origin + "/api/" + path);
    HttpURLConnection c = (HttpURLConnection) uri.toURL().openConnection();
    try {
      c.setInstanceFollowRedirects(false);
      c.setConnectTimeout(8000);
      c.setReadTimeout(10000);
      c.setRequestProperty("Origin", origin);
      // The app only contacts this origin. Include path-scoped refresh cookies for auth calls.
      StringJoiner token = new StringJoiner("; ");
      for (HttpCookie ck : cookies.getCookieStore().getCookies())
        if (!ck.hasExpired()
            && ("vela".equals(ck.getName())
                || ("vela_refresh".equals(ck.getName()) && path.startsWith("auth/"))))
          token.add(ck.getName() + "=" + ck.getValue());
      c.setRequestProperty("Cookie", token.toString());
      if (data != null) {
        c.setRequestMethod("POST");
        c.setDoOutput(true);
        c.setRequestProperty("Content-Type", "application/json");
        try (OutputStream out = c.getOutputStream()) {
          out.write(data.toString().getBytes(UTF_8));
        }
      }
      int status = c.getResponseCode();
      cookies.put(uri, c.getHeaderFields());
      if (status == 401 && !path.startsWith("auth/") && !retrying) {
        retrying = true;
        try {
          request("auth/refresh", new JSONObject());
          return request(path, data);
        } finally {
          retrying = false;
        }
      }
      if (status == 401 || status == 403) throw new Refused("登录或授权失效，请检查账号、套餐和设备");
      if (status != 200) throw new Refused("平台请求失败 HTTP " + status);
      try (InputStream in = c.getInputStream()) {
        return new JSONObject(new String(in.readNBytes(1048576), UTF_8));
      }
    } finally {
      c.disconnect();
    }
  }

  boolean retrying;

  void signIn() {
    String url = site.getText().toString().trim().replaceFirst("/$", "");
    String user = email.getText().toString().trim(), pass = password.getText().toString();
    password.setText("");
    task(
        () -> {
          URI u = URI.create(url);
          if (!"https".equals(u.getScheme())
              || u.getHost() == null
              || u.getUserInfo() != null
              || !u.getPath().isEmpty()
              || u.getQuery() != null
              || u.getFragment() != null) throw new Refused("请使用 HTTPS 站点根地址");
          cookies.getCookieStore().removeAll();
          origin = url;
          request("auth/login", new JSONObject().put("email", user).put("password", pass));
          ui(
              () -> {
                login.setVisibility(View.GONE);
                home.setVisibility(View.VISIBLE);
              });
          load();
        });
  }

  void load() throws Exception {
    account = request("desktop", null);
    JSONArray rows = account.getJSONArray("nodes");
    ArrayList<String> labels = new ArrayList<>();
    for (int i = 0; i < rows.length(); i++) labels.add(rows.getJSONObject(i).getString("name"));
    String caption =
        account.getString("title")
            + " · "
            + account.getString("until").substring(0, 10)
            + " 到期\n"
            + deviceName;
    ui(
        () -> {
          plan.setText(caption);
          nodes.setAdapter(
              new ArrayAdapter<>(this, android.R.layout.simple_spinner_dropdown_item, labels));
          note(labels.isEmpty() ? "没有在线节点" : "请选择节点");
        });
  }

  JSONObject find(JSONArray rows, String key, String value) throws Exception {
    for (int i = 0; i < rows.length(); i++) {
      JSONObject x = rows.getJSONObject(i);
      if (value.equals(x.optString(key))) return x;
    }
    return null;
  }

  void connect() {
    int index = nodes.getSelectedItemPosition();
    if (index < 0) return;
    task(
        () -> {
          nodeId = account.getJSONArray("nodes").getJSONObject(index).getString("id");
          JSONObject fresh = request("desktop", null);
          expires = java.time.Instant.parse(fresh.getString("until")).toEpochMilli();
          JSONObject d = find(fresh.getJSONArray("devices"), "name", deviceName);
          if (d == null) d = request("device/add", new JSONObject().put("name", deviceName));
          device = d.has("deviceId") ? d.getInt("deviceId") : d.getInt("id");
          JSONObject p =
              request(
                  "desktop/profile",
                  new JSONObject().put("deviceId", device).put("nodeId", nodeId));
          revision = p.getString("revision");
          serverKey = p.getString("publicKey");
          String priv = p.getString("privateKey"),
              host = p.getString("host"),
              ip = p.getString("address");
          int port = p.getInt("port");
          if (!priv.matches("[A-Za-z0-9+/]{43}=")
              || !serverKey.matches("[A-Za-z0-9+/]{43}=")
              || !host.matches("[A-Za-z0-9.-]{1,190}")
              || !ip.matches("10[.](9[6-9]|10[0-9]|11[01])[.][0-9]{1,3}[.][0-9]{1,3}")
              || port < 1
              || port > 65535) throw new Refused("节点配置无效");
          String text =
              "[Interface]\nPrivateKey="
                  + priv
                  + "\nAddress="
                  + ip
                  + "/32\nDNS=1.1.1.1\nMTU=1380\n[Peer]\nPublicKey="
                  + serverKey
                  + "\nEndpoint="
                  + host
                  + ":"
                  + port
                  + "\nAllowedIPs=0.0.0.0/0, ::/0\nPersistentKeepalive=25\n";
          Config cfg = Config.parse(new ByteArrayInputStream(text.getBytes(UTF_8)));
          started = verified = System.currentTimeMillis();
          if (!closed) backend.setState(this, Tunnel.State.UP, cfg);
          note("隧道启动，等待握手…");
        });
  }

  void check() {
    if (!up || closed) return;
    long now = System.currentTimeMillis();
    try {
      if (now >= expires) throw new Refused("套餐到期");
      Statistics stats = backend.getStatistics(this);
      long seen = 0;
      for (com.wireguard.crypto.Key k : stats.peers())
        seen = Math.max(seen, stats.peer(k).latestHandshakeEpochMillis());
      boolean valid = seen > 0 && seen >= started - 2000 && now - seen < 180000;
      if (!valid && now - started > 60000) throw new Refused("无法确认节点握手");
      if (now - verified > 15000) {
        JSONObject a = request("desktop", null);
        expires = java.time.Instant.parse(a.getString("until")).toEpochMilli();
        JSONObject d = find(a.getJSONArray("devices"), "id", String.valueOf(device)),
            n = find(a.getJSONArray("nodes"), "id", nodeId);
        if (d == null
            || d.getBoolean("paused")
            || !revision.equals(d.getString("revision"))
            || n == null
            || !serverKey.equals(n.getString("publicKey"))) throw new Refused("设备或节点已变更");
        verified = now;
      }
      note(
          valid
              ? "已连接 · ↓ " + stats.totalRx() / 1024 + " KiB   ↑ " + stats.totalTx() / 1024 + " KiB"
              : "等待握手…");
    } catch (Exception e) {
      if (e instanceof Refused || now - verified > 65000) {
        try {
          stop();
          note("已断开，请检查节点和授权");
        } catch (Exception ignored) {
          note("请在系统 VPN 设置中断开");
        }
      } else note("网络异常，正在复核");
    }
  }

  public String getName() {
    return "VelaMobile";
  }

  public void onStateChange(Tunnel.State s) {
    up = s == Tunnel.State.UP;
    ui(this::render);
  }

  void stop() throws Exception {
    if (up) backend.setState(this, Tunnel.State.DOWN, null);
  }

  protected void onDestroy() {
    closed = true;
    io.execute(
        () -> {
          try {
            stop();
          } catch (Exception ignored) {
          }
        });
    io.shutdown();
    super.onDestroy();
  }
}
