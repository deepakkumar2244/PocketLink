using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using QRCoder;

[assembly: System.Reflection.AssemblyCompany("DUOD Studio")]
[assembly: System.Reflection.AssemblyProduct("PocketLink")]
[assembly: System.Reflection.AssemblyFileVersion("0.2.0.0")]
sealed class AudioRelay : Form {
 const int Port=49827;
 static readonly Guid Pcm=new Guid("00000001-0000-0010-8000-00aa00389b71");
 static readonly Guid Float=new Guid("00000003-0000-0010-8000-00aa00389b71");
 readonly ComboBox addresses=new ComboBox();
 readonly Label state=new Label(), endpoint=new Label();
 readonly Button start=new RelayButton(), stop=new RelayButton(), refresh=new Button();
 readonly CheckBox tone=new CheckBox();
 readonly FlowLayoutPanel qrCard=new FlowLayoutPanel();
 readonly PictureBox qrImage=new PictureBox();
 Relay active;
 class Address {
  public IPAddress IP; public IPAddress Mask; public string Interface;
  public override string ToString(){return IP+"   ("+Interface+")";}
  public bool SameSubnet(IPAddress ip){
   byte[] a=IP.GetAddressBytes(), b=ip.GetAddressBytes(), m=Mask.GetAddressBytes();
   return b.Length==4 && Enumerable.Range(0,4).All(i=>(a[i]&m[i])==(b[i]&m[i]));
  }
 }
 class Relay {
  public TcpListener Server; public TcpClient Client; public volatile bool Stopping;
  public readonly object Sync=new object();
  public BlockingCollection<byte[]> Queue=new BlockingCollection<byte[]>(12);
  public string Code; public X509Certificate2 Certificate; public Address Local; public bool Tone; public WasapiLoopbackCapture Capture;
  public int Rate, Channels;
  public void Stop(){
   Stopping=true;
   try{Server.Stop();}catch{}
   lock(Sync){if(Client!=null)try{Client.Close();}catch{}}
  }
 }
 public static void Run(string[] args) {
  if(args.Length==2 && args[0]=="--self-test"){SelfTest(args[1]);return;}
  if(args.Length==2 && args[0]=="--qr-test"){
   using(var bitmap=MakeQr(IPAddress.Parse("192.168.1.29"),new string('A',64),new string('B',64)))bitmap.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);
   return;
  }
  Application.EnableVisualStyles();
  Application.SetCompatibleTextRenderingDefault(false);
  if (SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast) using (var splash=new StudioSplash()) splash.ShowDialog();
  Application.Run(new AudioRelay());
 }
 readonly Button[] navigation=new Button[3];
 readonly Panel[] pages=new Panel[3];
 readonly Panel sidebar=new Panel(), body=new Panel();
 readonly Button switchTheme=new Button();
 readonly Label pageTitle=new Label(), pageDetail=new Label();
 readonly string[] sections={"Audio","Smart Share","Screens"};
 readonly string[] descriptions={"Stream Windows audio to your Android phone.","Receive files from your phone over your private network.","Open your Android screen on Windows over USB."};
 readonly string themeFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PocketLink","theme-v2.txt");
 bool dark;
 int selected;
 AudioRelay(){
  Text="PocketLink"; ClientSize=new Size(920,Math.Min(750,Screen.PrimaryScreen.WorkingArea.Height-75)); MinimumSize=new Size(650,470);
  StartPosition=FormStartPosition.CenterScreen; Font=new Font("Segoe UI",10); AutoScaleMode=AutoScaleMode.Dpi;
  try{dark=File.ReadAllText(themeFile).Trim()=="dark";}catch(IOException){}catch(UnauthorizedAccessException){}
  var frame=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty};
  frame.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,168));
  frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  frame.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  Controls.Add(frame);
  sidebar.Dock=DockStyle.Fill;sidebar.Margin=Padding.Empty;frame.Controls.Add(sidebar,0,0);
  var rail=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12,20,12,16),Tag="rail"};
  sidebar.Controls.Add(rail);
  var mark=new StudioMark{Size=new Size(130,53),Margin=new Padding(4,0,4,24),Tag="mark",AccessibleName="DUOD Studio logo"};
  rail.Controls.Add(mark);
  for(int i=0;i<navigation.Length;i++){
   int idx=i;
   var b=new Button{Text=sections[i],TextAlign=ContentAlignment.MiddleLeft,Size=new Size(141,43),Margin=new Padding(0,0,0,7),Padding=new Padding(11,0,0,0),Tag="nav",AccessibleName=sections[i]};
   b.Click+=(s,e)=>Navigate(idx);navigation[i]=b;rail.Controls.Add(b);
  }
  body.Dock=DockStyle.Fill;body.Margin=Padding.Empty;frame.Controls.Add(body,1,0);
  var main=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(20,12,20,10)};
  main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));main.RowStyles.Add(new RowStyle(SizeType.AutoSize));main.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.Controls.Add(main);
  var heading=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,RowCount=2,Margin=new Padding(2,0,2,9)};
  heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  pageTitle.Font=new Font("Segoe UI",22,FontStyle.Bold);pageTitle.AutoSize=true;pageTitle.Margin=new Padding(0,0,0,0);
  pageDetail.AutoSize=true;pageDetail.Tag="muted";pageDetail.Margin=new Padding(0,1,0,5);
  switchTheme.AutoSize=true;switchTheme.Padding=new Padding(11,3,11,3);switchTheme.AccessibleName="Switch light or dark theme";
  switchTheme.Click+=(s,e)=>{dark=!dark;try{Directory.CreateDirectory(Path.GetDirectoryName(themeFile));File.WriteAllText(themeFile,dark?"dark":"light");}catch(IOException){}catch(UnauthorizedAccessException){}ApplyTheme();};
  heading.Controls.Add(pageTitle,0,0);heading.Controls.Add(pageDetail,0,1);heading.Controls.Add(switchTheme,1,0);main.Controls.Add(heading,0,0);
  var deck=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};main.Controls.Add(deck,0,1);
  for(int i=0;i<pages.Length;i++){pages[i]=new Panel{Dock=DockStyle.Fill,Visible=false};deck.Controls.Add(pages[i]);}
  var sharePanel=new SmartSharePanel(
    ()=>{var a=addresses.SelectedItem as Address;return a==null?null:a.IP;},
    ()=>{var a=addresses.SelectedItem as Address;return a==null?null:new Predicate<IPAddress>(a.SameSubnet);});
  sharePanel.Dock=DockStyle.Fill;sharePanel.Tag="card";pages[1].Controls.Add(sharePanel);
  var screens=new ScreenToolsTab{Dock=DockStyle.Fill,Tag="card"};pages[2].Controls.Add(screens);
  var content=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
  pages[0].Controls.Add(content);
  var layout=Stack(new Padding(0,0,7,0));content.Controls.Add(layout);
  var connection=Card(layout,"Windows audio","Select the network your phone is on.");
  Add(connection,new Label{Text="PC network address",AutoSize=true,Margin=new Padding(3,5,3,2)});
  addresses.DropDownStyle=ComboBoxStyle.DropDownList;addresses.Width=290;Add(connection,addresses);
  refresh.Text="Refresh networks";refresh.AutoSize=true;refresh.Click+=(s,e)=>RefreshNetworks();Add(connection,refresh);
  endpoint.AutoSize=true;endpoint.MaximumSize=new Size(330,0);endpoint.Margin=new Padding(3,7,3,0);endpoint.Tag="muted";Add(connection,endpoint);
  tone.Text="Test tone only (leave off for PC audio)";tone.AutoSize=true;Add(connection,tone);
  var buttons=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0,7,0,0)};
  start.Text="Start sharing";stop.Text="Stop";start.AutoSize=stop.AutoSize=true;stop.Enabled=false;start.Tag="primary";
  start.Click+=(s,e)=>StartRelay();stop.Click+=(s,e)=>StopRelay();buttons.Controls.Add(start);buttons.Controls.Add(stop);Add(connection,buttons);
  var pairing=Card(layout,"Pair your phone","On Android, open Audio and tap Scan PC QR.");
  state.Text="Idle";state.Font=new Font("Segoe UI",10,FontStyle.Bold);state.AutoSize=true;state.Tag="status";state.MaximumSize=new Size(330,0);Add(pairing,state);
  qrCard.AutoSize=true;qrCard.WrapContents=false;qrCard.FlowDirection=FlowDirection.LeftToRight;qrCard.Margin=new Padding(3,7,3,0);qrCard.Padding=new Padding(4);qrCard.Visible=false;
  qrImage.SizeMode=PictureBoxSizeMode.AutoSize;qrImage.TabStop=false;qrImage.AccessibleName="Current session pairing QR code";
  qrCard.Controls.Add(qrImage);Add(pairing,qrCard);
  Add(pairing,new Label{Text="One phone at a time on your private network. Keep sharing for automatic reconnect.",Tag="muted",AutoSize=true,MaximumSize=new Size(330,0),Margin=new Padding(3,8,3,0)});
  Action arrangeCards=()=>{
   bool wide=content.ClientSize.Width>=690;
   if(layout.ColumnCount==(wide?2:1)&&layout.GetRow(pairing)==(wide?0:1))return;
   layout.SuspendLayout();
   layout.ColumnCount=wide?2:1;layout.ColumnStyles.Clear();
   layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,wide?50:100));
   if(wide)layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   layout.SetCellPosition(connection,new TableLayoutPanelCellPosition(0,0));
   layout.SetCellPosition(pairing,new TableLayoutPanelCellPosition(wide?1:0,wide?0:1));
   connection.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
   pairing.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
   connection.Margin=new Padding(0,0,wide?7:0,9);pairing.Margin=new Padding(wide?7:0,0,0,9);
   layout.ResumeLayout(true);
  };
  content.Resize+=(s,e)=>arrangeCards();Shown+=(s,e)=>arrangeCards();
  FormClosing+=(s,e)=>{sharePanel.StopReceiving();StopRelay();};RefreshNetworks();Navigate(0);
 }
 static TableLayoutPanel Stack(Padding pad){
  var p=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=pad,ColumnCount=1,RowCount=0};
  p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return p;
 }
 static TableLayoutPanel Card(TableLayoutPanel host,string title,string subtitle){
  var p=Stack(new Padding(14,9,14,12));p.Tag="card";p.Margin=new Padding(0,0,0,9);p.Dock=DockStyle.Top;
  Add(p,new Label{Text=title,Font=new Font("Segoe UI",13,FontStyle.Bold),AutoSize=true});
  Add(p,new Label{Text=subtitle,Tag="muted",AutoSize=true,MaximumSize=new Size(330,0),Margin=new Padding(3,0,3,6)});
  Add(host,p);return p;
 }
 void Navigate(int index){
  selected=index;
  for(int i=0;i<pages.Length;i++){pages[i].Visible=i==index;if(i==index)pages[i].BringToFront();}
  pageTitle.Text=sections[index];pageDetail.Text=descriptions[index];
  AcceptButton=index==0?start:null;ApplyTheme();
 }
 void ApplyTheme(){
  bool hc=SystemInformation.HighContrast;
  var bg=hc?SystemColors.Window:dark?Color.FromArgb(15,22,38):Color.FromArgb(240,244,250);
  var card=hc?SystemColors.Window:dark?Color.FromArgb(24,34,53):Color.White;
  var ink=hc?SystemColors.WindowText:dark?Color.FromArgb(239,246,255):Color.FromArgb(21,34,55);
  var muted=hc?ink:dark?Color.FromArgb(168,187,211):Color.FromArgb(72,91,118);
  var edge=hc?SystemColors.WindowText:dark?Color.FromArgb(57,76,104):Color.FromArgb(194,207,224);
  var accent=hc?SystemColors.Highlight:Color.FromArgb(48,92,196);
  var link=hc?SystemColors.HotTrack:dark?Color.FromArgb(158,188,255):Color.FromArgb(38,76,163);
  switchTheme.Text=dark?"Light mode":"Dark mode";
  ThemeTree(this,bg,bg,card,ink,muted,edge,accent,link);
  sidebar.BackColor=hc?SystemColors.Window:Color.FromArgb(12,22,45);
  foreach(Control c in sidebar.Controls)if((string)c.Tag=="rail"){
   c.BackColor=sidebar.BackColor;
   foreach(Control mark in c.Controls)if((string)mark.Tag=="mark"){
    mark.BackColor=dark&&!hc?Color.Transparent:SystemColors.Window;
    mark.ForeColor=dark&&!hc?Color.White:hc?SystemColors.WindowText:Color.FromArgb(21,34,55);
    mark.Invalidate();
   }
  }
  for(int i=0;i<navigation.Length;i++){
   var b=navigation[i];b.BackColor=hc?(i==selected?SystemColors.Highlight:SystemColors.Window):i==selected?Color.FromArgb(39,69,133):Color.FromArgb(12,22,45);
   b.ForeColor=hc?(i==selected?SystemColors.HighlightText:SystemColors.WindowText):Color.FromArgb(239,246,255);
   b.FlatAppearance.BorderColor=b.BackColor;b.Font=new Font("Segoe UI",10,i==selected?FontStyle.Bold:FontStyle.Regular);
  }
 }
 static void ThemeTree(Control c,Color parent,Color bg,Color card,Color ink,Color muted,Color edge,Color accent,Color link){
  var tag=c.Tag as string;var surface=tag=="card"?card:parent;
  c.BackColor=surface;c.ForeColor=tag=="muted"?muted:tag=="status"?link:ink;
  bool primary=tag=="primary" || c.Text=="Start receiving" || c.Text=="Open phone screen";
  var b=c as Button;
  if(b!=null){
   b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=primary?accent:edge;
   b.BackColor=primary?accent:card;b.ForeColor=primary?Color.White:ink;
   if(tag!="nav"){b.Padding=new Padding(8,3,8,3);b.Margin=new Padding(3,3,5,3);}
  }
  if(c is ComboBox||c is TextBox||c is ListBox)c.BackColor=bg;
  if(c is PictureBox)c.BackColor=Color.White;
  if(tag=="mark")c.BackColor=Color.White;
  var url=c as LinkLabel;if(url!=null){url.LinkColor=link;url.ActiveLinkColor=link;url.VisitedLinkColor=link;}
  foreach(Control child in c.Controls)ThemeTree(child,surface,bg,card,ink,muted,edge,accent,link);
 }

 static void Add(TableLayoutPanel panel,Control c){int row=panel.RowCount++; panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(c,0,row);}
 static IEnumerable<Address> FindNetworks(){
  foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up && (x.NetworkInterfaceType==NetworkInterfaceType.Wireless80211 || x.NetworkInterfaceType==NetworkInterfaceType.Ethernet || x.NetworkInterfaceType==NetworkInterfaceType.GigabitEthernet))){
   foreach(var ip in nic.GetIPProperties().UnicastAddresses.Where(x=>x.Address.AddressFamily==AddressFamily.InterNetwork && x.IPv4Mask!=null)){
    byte[] b=ip.Address.GetAddressBytes();
    if(b[0]==10 || (b[0]==192 && b[1]==168) || (b[0]==172 && b[1]>=16 && b[1]<=31))
     yield return new Address{IP=ip.Address,Mask=ip.IPv4Mask,Interface=nic.Name};
   }
  }
 }
 void RefreshNetworks(){
  addresses.Items.Clear();
  foreach(var address in FindNetworks().OrderBy(a=>a.Interface.StartsWith("vEthernet",StringComparison.OrdinalIgnoreCase) || a.Interface.IndexOf("Virtual",StringComparison.OrdinalIgnoreCase)>=0))addresses.Items.Add(address);
  if(addresses.Items.Count>0)addresses.SelectedIndex=0;
  start.Enabled=addresses.Items.Count>0;
  state.Text=start.Enabled?"Ready. Select the IP your phone can reach.":"No private IPv4 found. Connect to the phone hotspot or the same router, then refresh.";
  try{using(var en=new MMDeviceEnumerator())using(var dev=en.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia)){endpoint.Text="Windows output: "+dev.FriendlyName;}}
  catch{endpoint.Text="No Windows audio output found. Enable an output or use a trusted virtual audio output, then refresh.";}
 }
 static string Code(){byte[] b=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);return BitConverter.ToString(b).Replace("-","");}
 static Bitmap MakeQr(IPAddress ip,string code,string pin){
  string payload=String.Format(CultureInfo.InvariantCulture,"PLA1|{0}|{1}|{2}|{3}",ip,Port,code,pin);
  using(var generator=new QRCodeGenerator())
  using(var data=generator.CreateQrCode(payload,QRCodeGenerator.ECCLevel.M))
  using(var qr=new QRCode(data))return qr.GetGraphic(4,Color.Black,Color.White,true);
 }
 void ClearQr(){
  var old=qrImage.Image;qrImage.Image=null;qrCard.Visible=false;
  if(old!=null)old.Dispose();
 }
 void StartRelay(){
  ClearQr();
  var address=addresses.SelectedItem as Address;if(address==null)return;
  var r=new Relay{Code=Code(),Local=address,Tone=tone.Checked};
  try {
   InitAudio(r);
   r.Certificate=PocketTls.NewCertificate();
   r.Server=new TcpListener(address.IP,Port);r.Server.Start(3);
   qrImage.Image=MakeQr(address.IP,r.Code,PocketTls.Pin(r.Certificate));qrCard.Visible=true;
   active=r; start.Enabled=refresh.Enabled=addresses.Enabled=tone.Enabled=false;stop.Enabled=true;
   state.Text="Waiting for your phone…";
   new Thread(()=>Serve(r,msg=>Post(r,msg))){IsBackground=true,Name="Pocket Audio Relay"}.Start();
  }catch(Exception ex){
   StopRelay();
   if(r.Capture!=null)r.Capture.Dispose();
   if(r.Server!=null)r.Stop();
   if(r.Certificate!=null)r.Certificate.Dispose();
   state.Text="Cannot start: "+ex.Message+" Check your Windows audio output or try the test tone.";
  }
 }
 void Post(Relay r,string msg){
  if(IsDisposed || Disposing)return;
  try{BeginInvoke(new Action(()=>{if(ReferenceEquals(active,r)){if(msg.StartsWith("Listener stopped:",StringComparison.Ordinal))StopRelay();state.Text=msg;}}));}catch(InvalidOperationException){}
 }
 void StopRelay(){
  var r=active; active=null; ClearQr();
  if(r!=null)r.Stop();
  state.Text="Stopped."; stop.Enabled=false;refresh.Enabled=addresses.Enabled=tone.Enabled=true;start.Enabled=addresses.Items.Count>0;
 }
 static void InitAudio(Relay r){
  if(r.Tone){r.Rate=48000;r.Channels=2;return;}
  r.Capture=new WasapiLoopbackCapture(); var fmt=r.Capture.WaveFormat;
  r.Rate=fmt.SampleRate;r.Channels=fmt.Channels==1?1:2;
  var ext=fmt as WaveFormatExtensible;
  bool isFloat=fmt.Encoding==WaveFormatEncoding.IeeeFloat || (ext!=null && ext.SubFormat==Float);
  bool isPcm=fmt.Encoding==WaveFormatEncoding.Pcm || (ext!=null && ext.SubFormat==Pcm);
  int bits=fmt.BitsPerSample, n=fmt.Channels;
  if(r.Rate<8000 || r.Rate>192000 || n<1 || !(isFloat && bits==32 || isPcm && (bits==16 || bits==24 || bits==32)))
    throw new InvalidOperationException("Unsupported output format: "+fmt);
  r.Capture.DataAvailable+=(s,e)=>{
   if(e.BytesRecorded<=0 || r.Stopping)return;
   var buf=ConvertPcm(e.Buffer,e.BytesRecorded,n,bits,isFloat,r.Channels);
   if(buf.Length==0)return;
   byte[] old;
   if(!r.Queue.TryAdd(buf)){r.Queue.TryTake(out old);r.Queue.TryAdd(buf);}
  };
 }
 static int Sample(byte[] b,int o,int bits,bool f){
  if(f){float x=BitConverter.ToSingle(b,o);if(float.IsNaN(x))return 0;return (int)(Math.Max(-1f,Math.Min(1f,x))*32767);}
  if(bits==16)return (short)(b[o]|(b[o+1]<<8));
  if(bits==24)return (short)(b[o+1]|(b[o+2]<<8));
  return (short)(b[o+2]|(b[o+3]<<8));
 }
 static byte[] ConvertPcm(byte[] b,int len,int n,int bits,bool f,int channels){
  int k=bits/8, frames=len/(k*n);
  if(!f && bits==16 && n==channels){var copy=new byte[frames*n*2];Buffer.BlockCopy(b,0,copy,0,copy.Length);return copy;}
  var result=new byte[frames*channels*2];
  for(int j=0;j<frames;j++)for(int c=0;c<channels;c++){
   int o=j*k*n, a=Sample(b,o+c*k,bits,f);
   if(n>2){a+=(int)(.7*Sample(b,o+2*k,bits,f)); for(int ex=4+c;ex<n;ex+=2)a+=Sample(b,o+ex*k,bits,f)/3;}
   a=Math.Max(-32768,Math.Min(32767,a));int at=(j*channels+c)*2;result[at]=(byte)a;result[at+1]=(byte)(a>>8);
  }return result;
 }
 static void Serve(Relay r,Action<string> status){
  try{
   while(!r.Stopping){
    var client=r.Server.AcceptTcpClient();
    lock(r.Sync){if(r.Stopping){client.Close();break;}r.Client=client;}
    try{
     if(!r.Local.SameSubnet(((IPEndPoint)client.Client.RemoteEndPoint).Address))continue;
     client.NoDelay=true;client.ReceiveTimeout=2000;client.SendTimeout=1200;client.SendBufferSize=8192;
     using(var stream=PocketTls.Accept(client,r.Certificate)){
      if(!Authenticate(stream,r.Code)){var denied=Encoding.ASCII.GetBytes("PLA1 DENIED\n");stream.Write(denied,0,denied.Length);continue;}
      status("Streaming to "+((IPEndPoint)client.Client.RemoteEndPoint).Address);
      StreamAudio(r,client,stream);
     }
    }catch(Exception ex){if(!r.Stopping && !(ex is System.IO.IOException) && !(ex is SocketException))status("Audio stopped: "+ex.Message);}
    finally{client.Close();lock(r.Sync)r.Client=null;}
    if(!r.Stopping)status("Waiting for your phone…");
   }
  }catch(Exception ex){if(!r.Stopping)status("Listener stopped: "+ex.Message);}
  finally{if(r.Capture!=null)r.Capture.Dispose();if(r.Certificate!=null)r.Certificate.Dispose();r.Stop();}
 }
 static bool Authenticate(Stream s,string code){
  int mismatch=0;
  var until=DateTime.UtcNow.AddSeconds(2);
  for(int i=0;i<code.Length;i++){if(DateTime.UtcNow>until)return false;int got=s.ReadByte();if(got<0)return false;mismatch|=got^code[i];}
  return s.ReadByte()==10 && mismatch==0;
 }
 static void StreamAudio(Relay r,TcpClient client,Stream stream){
  int samples=r.Rate/50; byte[] blank=new byte[samples*r.Channels*2];
  var header=Encoding.ASCII.GetBytes(String.Format(CultureInfo.InvariantCulture,"PLA1 {0} {1}\n",r.Rate,r.Channels));
  byte[] data;while(r.Queue.TryTake(out data)){}
  bool capturing=false; var ended=new ManualResetEventSlim(false);
  EventHandler<StoppedEventArgs> onStopped=(s,e)=>ended.Set();
  try{
   if(r.Capture!=null){r.Capture.RecordingStopped+=onStopped; r.Capture.StartRecording();capturing=true;}
   stream.Write(header,0,header.Length);
   double phase=0; var sinceAudio=System.Diagnostics.Stopwatch.StartNew();
   while(!r.Stopping && !ended.IsSet){
    if(client.Client.Poll(0,SelectMode.SelectRead) && client.Client.Available==0)break;
    if(r.Tone){
     for(int i=0;i<samples;i++){short value=(short)(Math.Sin(phase)*2200);phase=(phase+2*Math.PI*440/r.Rate)%(2*Math.PI);for(int c=0;c<r.Channels;c++){int at=(i*r.Channels+c)*2;blank[at]=(byte)value;blank[at+1]=(byte)(value>>8);}}
     stream.Write(blank,0,blank.Length);Thread.Sleep(20);
    }else if(r.Queue.TryTake(out data,20)){stream.Write(data,0,data.Length);sinceAudio.Restart();}
    else if(sinceAudio.ElapsedMilliseconds>=160)stream.Write(blank,0,blank.Length);
   }
  }finally{
   if(capturing){try{r.Capture.StopRecording();ended.Wait(1000);}catch{}}
   if(r.Capture!=null)r.Capture.RecordingStopped-=onStopped;
  }
 }
 static void SelfTest(string path){
  var log=new List<string>();
  foreach(bool testTone in new[]{true,false}){
   var r=new Relay{Tone=testTone,Code=Code(),Local=new Address{IP=IPAddress.Loopback,Mask=IPAddress.Parse("255.0.0.0")}};
   try{
    InitAudio(r);r.Certificate=PocketTls.NewCertificate();var pin=PocketTls.Pin(r.Certificate);r.Server=new TcpListener(IPAddress.Loopback,0);r.Server.Start();
    var server=new Thread(()=>Serve(r,s=>{})){IsBackground=true};server.Start();
    int port=((IPEndPoint)r.Server.LocalEndpoint).Port;
    using(var bad=new TcpClient("127.0.0.1",port)){bad.ReceiveTimeout=2500;using(var bs=PocketTls.Connect(bad,pin)){var invalid=Encoding.ASCII.GetBytes(new string('0',64)+"\n");bs.Write(invalid,0,invalid.Length);if(ReadAsciiLine(bs)!="PLA1 DENIED")throw new Exception("Bad key accepted");}}
    using(var client=new TcpClient("127.0.0.1",port)){
     client.ReceiveTimeout=4000;var stream=PocketTls.Connect(client,pin);var request=Encoding.ASCII.GetBytes(r.Code+"\n");stream.Write(request,0,request.Length);
     var b=new StringBuilder();int next;while((next=stream.ReadByte())!=10 && next>=0 && b.Length<50)b.Append((char)next);
     if(next!=10 || !b.ToString().StartsWith("PLA1 "))throw new Exception("Invalid header");
     using(var player=testTone?null:new System.Media.SoundPlayer(new System.IO.MemoryStream(TestWav()))){
      if(player!=null)player.PlayLooping();
      var pcm=new byte[4096]; bool signal=false;
      for(int i=0;i<40 && !signal;i++){int read=stream.Read(pcm,0,pcm.Length);if(read==0)break;signal=pcm.Take(read).Any(x=>x!=0);}
      if(player!=null)player.Stop();
      if(!signal)throw new Exception("No nonzero PCM received");
      log.Add((testTone?"Tone":"WASAPI loopback")+" PASS: "+b+" and nonzero PCM; wrong key rejected");
     }
    }
    r.Stop();server.Join(3000);
   }catch(Exception e){if(r.Server!=null)r.Stop();log.Add((testTone?"Tone":"WASAPI loopback")+" FAIL: "+e.GetType().Name+" "+e.Message);}
  }
  System.IO.File.WriteAllLines(path,log);
 }
 static string ReadAsciiLine(Stream s){var result=new StringBuilder();for(int i=0;i<64;i++){int x=s.ReadByte();if(x==10)return result.ToString();if(x<0)throw new EndOfStreamException();result.Append((char)x);}throw new IOException("Handshake line exceeds limit");}
 static byte[] TestWav(){
  using(var s=new System.IO.MemoryStream())using(var w=new System.IO.BinaryWriter(s)){
   const int n=22050; w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+n*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(n);w.Write(n*2);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(n*2);
   for(int j=0;j<n;j++)w.Write((short)(1500*Math.Sin(j*2*Math.PI*440/n)));return s.ToArray();
  }
 }
}
sealed class Bootstrap {
 [STAThread] static void Main(string[] args){
  AppDomain.CurrentDomain.AssemblyResolve+=(sender,eventArgs)=>{
   string name=new System.Reflection.AssemblyName(eventArgs.Name).Name;
   if(name!="NAudio" && name!="QRCoder")return null;
   using(var src=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".dll"))
   using(var buffer=new System.IO.MemoryStream()){src.CopyTo(buffer);return System.Reflection.Assembly.Load(buffer.ToArray());}
  };
  Start(args);
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static void Start(string[] args){AudioRelay.Run(args);}
}


sealed class RelayButton : Button {
 protected override void OnPaint(PaintEventArgs e){
  if(Enabled||SystemInformation.HighContrast){base.OnPaint(e);return;}
  e.Graphics.Clear(BackColor);
  using(var pen=new Pen(FlatAppearance.BorderColor))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
  var color=BackColor.GetBrightness()<0.45f?Color.FromArgb(145,165,194):Color.FromArgb(104,120,140);
  TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
 }
}

sealed class StudioMark : Control {
 static readonly Image Logo=LoadLogo();
 static Image LoadLogo() {
  using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("DUODStudio.png"))
  using(var img=Image.FromStream(stream)) return new Bitmap(img);
 }
 public StudioMark(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor,true);BackColor=Color.Transparent;}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);
  if(Width<=0 || Height<=0)return;
  var g=e.Graphics;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  float scale=Math.Min((float)Width/Logo.Width,(float)Height/Logo.Height);
  float w=Logo.Width*scale,h=Logo.Height*scale;
  var tint=new System.Drawing.Imaging.ColorMatrix(new[]{
   new[]{0f,0f,0f,0f,0f},new[]{0f,0f,0f,0f,0f},new[]{0f,0f,0f,0f,0f},
   new[]{0f,0f,0f,1f,0f},new[]{ForeColor.R/255f,ForeColor.G/255f,ForeColor.B/255f,0f,1f}});
  using(var attr=new System.Drawing.Imaging.ImageAttributes()){
   attr.SetColorMatrix(tint);
   g.DrawImage(Logo,Rectangle.Round(new RectangleF((Width-w)/2,(Height-h)/2,w,h)),0,0,Logo.Width,Logo.Height,GraphicsUnit.Pixel,attr);
  }
 }
}
sealed class StudioSplash : Form {
 readonly System.Windows.Forms.Timer fade=new System.Windows.Forms.Timer{Interval=16};
 readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
 public StudioSplash(){
  var ink=Color.FromArgb(21,28,46);
  BackColor=Color.FromArgb(246,247,251);ClientSize=new Size(320,240);FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;ShowInTaskbar=false;Opacity=0;
  Controls.Add(new StudioMark{Bounds=new Rectangle(45,74,230,90),ForeColor=ink,AccessibleName="DUOD Studio logo"});

  Shown+=(s,e)=>{clock.Start();fade.Start();};fade.Tick+=(s,e)=>{var t=clock.ElapsedMilliseconds;if(t>=860){fade.Stop();Close();}else Opacity=Math.Max(0,Math.Min(1,Math.Min(t/240d,(860-t)/200d)));};
  KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
 }
 protected override void Dispose(bool disposing){if(disposing)fade.Dispose();base.Dispose(disposing);}
}
