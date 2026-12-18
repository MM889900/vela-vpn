using System;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Net;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace Vela {
 sealed class Desk : Form {
    static readonly Color Ink=Color.FromArgb(10,52,45), Green=Color.FromArgb(8,118,93), Lime=Color.FromArgb(207,255,145);
    readonly TextBox site=new TextBox(), email=new TextBox(), pass=new TextBox();
    readonly ComboBox devices=new ComboBox(), nodes=new ComboBox();
    readonly Panel loginPanel=new Panel(), desk=new Panel();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer(){Interval=1000};
    Label plan, status, usage, duration;
    Button power, signIn, reload, logout;
    Portal api;
    Plan subscription;
    Gateway selected;
    Profile profile;
    int device;
    bool busy,active,exit,checking;
    long since,verified;
    int epoch;
    static Label TextAt(Control parent,string value,int x,int y,int w,int h,float size,bool bold=false){
        var c=new Label {Text=value,AutoSize=false,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,
            Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular)};
        c.SetBounds(x,y,w,h);parent.Controls.Add(c);return c;
    }
    static Button Btn(Control parent,string text,int x,int y,int w,int h,bool light=false){
        var c=new Button {Text=text,FlatStyle=FlatStyle.Flat,ForeColor=light?Ink:Color.White,
          BackColor=light?Color.FromArgb(228,241,235):Green,Cursor=Cursors.Hand,Font=new Font("Microsoft YaHei UI",11,FontStyle.Bold)};
        c.FlatAppearance.BorderSize=0;c.SetBounds(x,y,w,h);parent.Controls.Add(c);return c;
    }
    static void Field(Control panel,Control c,string label,int y){
        TextAt(panel,label,30,y,368,27,10,true);
        c.SetBounds(30,y+30,368,34);panel.Controls.Add(c);
    }
    Desk(){
        Text="帆行 Vela  ·  Windows";Font=new Font("Microsoft YaHei UI",11);
        BackColor=Color.White;ForeColor=Ink;ClientSize=new Size(428,612);
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        var top=new Panel{BackColor=Ink,ForeColor=Color.White};top.SetBounds(0,0,428,86);Controls.Add(top);
        TextAt(top,"帆行 Vela",28,12,215,56,22,true);
        TextAt(top,"WIREGUARD   /   VPN",242,24,178,36,9,true).ForeColor=Lime;
        foreach(var panel in new[]{loginPanel,desk}){panel.SetBounds(0,86,428,444);Controls.Add(panel);}
        TextAt(loginPanel,"登录你的账号",30,12,368,50,17,true);
        Field(loginPanel,site,"平台网址",74);
        site.Text="https://ios3.cn";
        site.ReadOnly=true;
        Field(loginPanel,email,"邮箱",154);
        Field(loginPanel,pass,"密码",234);
        pass.UseSystemPasswordChar=true;
        signIn=Btn(loginPanel,"登录   →",30,322,368,50); AcceptButton=signIn;
        TextAt(loginPanel,"请只登录你信任的站点。密码不会保存到磁盘。",30,381,370,43,9);
        desk.Visible=false;
        plan=TextAt(desk,"",30,6,368,54,10,true);
        devices.DropDownStyle=nodes.DropDownStyle=ComboBoxStyle.DropDownList;
        Field(desk,devices,"本机设备",62);Field(desk,nodes,"连接节点",135);
        power=Btn(desk,"连接",30,217,368,76);power.Font=new Font("Microsoft YaHei UI",17,FontStyle.Bold);
        duration=TextAt(desk,"未连接",30,302,368,31,12,true);
        usage=TextAt(desk,"",30,335,368,29,10);
        reload=Btn(desk,"刷新 / 测延迟",30,385,178,43,true);
        logout=Btn(desk,"退出登录",220,385,178,43,true);
        status=TextAt(this,"准备就绪",28,530,372,74,10);
        signIn.Click+=async (s,e)=>await Guard(SignIn);
        power.Click+=async (s,e)=>await Guard(active?(Func<Task>)Disconnect:Connect);
        reload.Click+=async (s,e)=>await Guard(async delegate{await LoadPlan();});
        logout.Click+=async (s,e)=>await Guard(SignOut);
        timer.Tick+=async (s,e)=>await Tick();
        Shown+=async (s,e)=>{
            if(Tunnel.Leftover()){
                active=true;
                loginPanel.Visible=false;desk.Visible=true;
                await Guard(Disconnect);
            }
            if(!Tunnel.Installed)Note("请先安装 WireGuard for Windows x64，再连接。",true);
        };
        FormClosing+=async (s,e)=>{
            if(exit)return;
            if(busy){e.Cancel=true;Note("请等待当前操作结束后再关闭。",true);return;}
            if(!active&&api==null)return;
            e.Cancel=true;
            await Guard(SignOut);
            if(!active){exit=true;BeginInvoke((Action)Close);}
        };
    }
    void Note(string s,bool alert=false){status.Text=s;status.ForeColor=alert?Color.Maroon:Green;}
    void ControlsState(){
        power.Enabled=signIn.Enabled=logout.Enabled=!busy;
        devices.Enabled=nodes.Enabled=reload.Enabled=!busy&&!active;
        power.Text=active?"断开连接":"连接";
        power.BackColor=active?Ink:Green;
    }
    async Task Guard(Func<Task> job){
        if(busy)return;
        busy=true;ControlsState();
        try{await job();}
        catch(Exception ex){Note(ex is TaskCanceledException?"请求超时，请检查网络。":ex.Message,true);}
        finally{busy=false;ControlsState();}
    }
    async Task SignIn(){
        if(api!=null)api.Dispose();
        api=new Portal(site.Text);Note("正在验证账号…");
        var credentials=new Login{email=email.Text.Trim(), password=pass.Text};
        pass.Clear();
        try{await api.Call<Result>("auth/login",credentials);}
        catch{api.Dispose();api=null;throw;}
        finally{credentials.password=null;}
        loginPanel.Visible=false;desk.Visible=true;AcceptButton=null;
        await LoadPlan();
    }
    async Task SignOut(){
        if(active)await Disconnect();
        if(api!=null){
            try{await api.Call<Result>("auth/logout",new object());}catch{Note("本地已退出，远端会话撤销未确认。",true);}
            api.Dispose();api=null;
        }
        ClearPlan();desk.Visible=false;loginPanel.Visible=true;AcceptButton=signIn;
    }
    void ClearPlan(){subscription=null;devices.Items.Clear();nodes.Items.Clear();plan.Text="";usage.Text="";duration.Text="未连接";}
    void ShowQuota(Plan p){
        plan.Text=p.title+"   ·   "+p.Expires.ToLocalTime().ToString("yyyy-MM-dd HH:mm")+" 到期\r\n剩余 "+
            ((long.Parse(p.quota)-long.Parse(p.used))/1073741824d).ToString("0.00")+" GiB";
    }
    async Task LoadPlan(){
        ClearPlan();Note("正在获取套餐和节点…");
        var p=await api.Call<Plan>("desktop");
        ShowQuota(p);subscription=p;
        foreach(var d in p.devices)devices.Items.Add(d);
        if(p.devices.Length<p.slots) devices.Items.Add("＋ 为此电脑创建独立设备");
        if(devices.Items.Count>0){
            var match=p.devices.FirstOrDefault(d=>d.name==Environment.MachineName);
            devices.SelectedIndex=match!=null?Array.IndexOf(p.devices,match):(p.devices.Length<p.slots?devices.Items.Count-1:-1);
        }
        // Limit parallel ICMP requests. A blocked echo does not mean the VPN is offline.
        for(int i=0;i<p.nodes.Length;i+=8)
            await Task.WhenAll(p.nodes.Skip(i).Take(8).Select(n=>n.Probe()));
        nodes.Items.Add("自动选择 · 优先低延迟");
        foreach(var n in p.nodes.OrderBy(x=>x.latency<0?Int32.MaxValue:x.latency))nodes.Items.Add(n);
        nodes.SelectedIndex=0;
        Note(p.nodes.Length==0?"暂无可用节点，请联系管理员。":"请确认本机设备。切换节点前请先断开。",p.nodes.Length==0);
    }
    async Task Connect(){
        if(!Tunnel.Installed)throw new IOException("请先安装官方 WireGuard for Windows x64。");
        if(subscription==null||nodes.Items.Count<2)throw new IOException("请确认套餐和节点后刷新。");
        if(devices.SelectedIndex<0)throw new IOException("设备名额已满，请选择本机原有设备或从用户中心移除旧设备。");
        selected=(Gateway)nodes.Items[Math.Max(nodes.SelectedIndex,1)];
        var d=devices.SelectedItem as Device;
        if(d==null){
            var added=await api.Call<Result>("device/add",new AddDevice{name=Environment.MachineName});
            device=added.deviceId;
            devices.Items[devices.SelectedIndex]=new Device{id=device,name=Environment.MachineName};
        }else{
            if(d.paused)throw new IOException("设备授权已暂停，请在用户中心恢复。");
            if(d.name!=Environment.MachineName && MessageBox.Show("请确认这是本机的配置。多个设备共用同一配置会导致连接异常。继续？","确认设备",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            device=d.id;
        }
        Note("正在获取节点配置…");
        profile=await api.Call<Profile>("desktop/profile",new SelectProfile{nodeId=selected.id,deviceId=device});
        if(!subscription.nodes.Any(n=>n.id==selected.id&&profile.publicKey==n.publicKey&&profile.host==n.host&&profile.port==n.port))
            throw new IOException("节点配置已变更，请刷新。");
        Note("正在启动隧道，等待握手…");
        since=Tunnel.Stamp();
        try{
            await Task.Run(()=>Tunnel.Start(profile));
            handshake=false;active=true;verified=since;epoch++;
            timer.Start();duration.Text="正在连接 · "+selected.name;
            Note("等待 WireGuard 握手，最多 45 秒。可随时断开。");
        }catch{
            active=Tunnel.Leftover();profile=null;
            if(active)Note("启动失败，请断开并检查残留服务。",true);
            throw;
        }
    }
    async Task Disconnect(){
        timer.Stop();epoch++;
        try{await Task.Run((Action)Tunnel.Stop);}
        catch{duration.Text="断开未确认";throw;}
        active=false;profile=null;usage.Text="";duration.Text="未连接";Note("已断开，系统恢复原有网络。");
        if(api==null){desk.Visible=false;loginPanel.Visible=true;}
    }
    bool handshake;
    async Task Tick(){
        if(!active||busy||checking||profile==null)return;
        checking=true;
        int id=epoch;
        string disconnectReason=null;
        try{
            var current=profile;
            long start=since;
            if(subscription.Expires<=DateTime.UtcNow)throw new Denied("套餐到期");
            var ok=await Task.Run(()=>Tunnel.Connected(current.publicKey,start));
            if(id!=epoch)return;
            long elapsed=Tunnel.Stamp()-start;
            if(!ok){
                if(handshake||elapsed>45)throw new Denied("未检测到有效握手");
            }else{
                var bytes=await Task.Run(()=>Tunnel.Usage());
                if(id!=epoch)return;
                handshake=true;
                duration.Text="已连接   "+TimeSpan.FromSeconds(elapsed).ToString(@"d\.hh\:mm\:ss");
                usage.Text=bytes;
                Note(selected.name+"  ·  最近握手正常");
            }
            if(Tunnel.Stamp()-verified>=15){
                var fresh=await api.Call<Plan>("desktop");
                if(id!=epoch)return;
                if(!fresh.Valid(device,selected,current.revision))throw new Denied("设备、套餐或节点已变更");
                subscription=fresh;ShowQuota(fresh);verified=Tunnel.Stamp();
            }
        }catch(Exception ex){
            if(id!=epoch)return;
            if(ex is Denied || Tunnel.Stamp()-verified>60 || ex is IOException && Tunnel.Stamp()-since>45){
                disconnectReason=ex.Message;
            }else{duration.Text="连接状态待确认";Note("正在重试验证，持续失败将断开。",true);}
        }finally{checking=false;}
        if(disconnectReason!=null && id==epoch)
            await Guard(async delegate{await Disconnect();Note(disconnectReason+"，已断开。",true);});
    }
    [STAThread] static void Main(){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)){
            MessageBox.Show("控制 WireGuard 服务需要管理员权限，请右键选择“以管理员身份运行”。","帆行 Vela");return;
        }
        bool first;
        using(var single=new Mutex(true,@"Global\VelaDesktopSwitchV1",out first)){
            if(!first){MessageBox.Show("Vela 已在运行。");return;}
            Application.Run(new Desk());
        }
    }
 }
}
