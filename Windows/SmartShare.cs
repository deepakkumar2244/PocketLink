using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using QRCoder;

// The QR is a separate, short-lived capability. Never reuse the audio pairing code here.
internal sealed class SmartSharePanel : UserControl {
 const int Port = 49826;
 readonly Func<IPAddress> local;
 readonly Func<Predicate<IPAddress>> subnet;
 readonly PictureBox qr = new PictureBox { Size = new Size(220,220), SizeMode = PictureBoxSizeMode.Zoom, Visible = false };
 readonly Label status = new Label { AutoSize = true, MaximumSize = new Size(450,0), Text = "Receiving is off." };
 readonly Button start = new Button { Text = "Start receiving", AutoSize = true };
 readonly Button stop = new Button { Text = "Stop receiving", AutoSize = true, Enabled = false };
 readonly ListBox files = new ListBox { Width = 432, Height = 104, AccessibleName = "Received files" };
 readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PocketLink", "Received");
 Session current;
 sealed class Session {
  public readonly object Gate = new object();
  public TcpListener Listener;
  public TcpClient Client;
  public volatile bool Stopped;
  public byte[] Key; public X509Certificate2 Certificate;
  public Predicate<IPAddress> Allow;
 }
 public SmartSharePanel(Func<IPAddress> address, Func<Predicate<IPAddress>> captureSubnet) {
  local=address; subnet=captureSubnet;
  var box = new FlowLayoutPanel { Dock=DockStyle.Fill, AutoScroll=true, FlowDirection=FlowDirection.TopDown,
    WrapContents=false, Padding=new Padding(20), BackColor=SystemColors.Window, ForeColor=SystemColors.WindowText };
  box.Controls.Add(new Label { Text="Smart Share", Font=new Font("Segoe UI",20,FontStyle.Bold), AutoSize=true });
  box.Controls.Add(new Label { Text="Send photos, videos or files from your Android phone.\nConnect both devices to the same private network, then scan the Smart Share QR.",
    MaximumSize=new Size(450,0), AutoSize=true, Margin=new Padding(3,8,3,14) });
  var buttons = new FlowLayoutPanel { AutoSize=true, WrapContents=false }; buttons.Controls.Add(start); buttons.Controls.Add(stop); box.Controls.Add(buttons);
  box.Controls.Add(status); box.Controls.Add(qr);
  box.Controls.Add(new Label { Text="Received this session", AutoSize=true, Margin=new Padding(3,12,3,3) }); box.Controls.Add(files);
  var open = new Button { Text="Open received folder", AutoSize=true }; box.Controls.Add(open);
  open.Click += (s,e) => { try { Directory.CreateDirectory(folder); Process.Start("explorer.exe", "\"" + folder + "\""); }
    catch { status.Text="Could not open the received folder."; } };
  start.Click += (s,e) => Start(); stop.Click += (s,e) => StopReceiving();
  Controls.Add(box);
 }
 void Start() {
  if(current != null) return;
  var address = local();
  if(address == null) { status.Text="Choose a private PC address in the Audio tab first."; return; }
  var session = new Session { Allow=subnet(), Key=ShareWire.RandomBytes(32), Listener=new TcpListener(address,Port) };
  try {
   Directory.CreateDirectory(folder);
   session.Certificate=PocketTls.NewCertificate();
   session.Listener.Start(2);
   string pin=PocketTls.Pin(session.Certificate);
   var payload=String.Format(CultureInfo.InvariantCulture,"PARS1|{0}|{1}|{2}|{3}",address,Port,pin,Hex(session.Key));
   using(var gen=new QRCodeGenerator()) using(var data=gen.CreateQrCode(payload,QRCodeGenerator.ECCLevel.M))
   using(var image=new QRCode(data)) qr.Image=image.GetGraphic(5);
   current=session; files.Items.Clear(); qr.Visible=true; start.Enabled=false; stop.Enabled=true;
   status.Text="Ready. Scan this QR under Smart Share on your phone.";
   new Thread(()=>{try{Listen(session);}finally{session.Certificate.Dispose();Array.Clear(session.Key,0,session.Key.Length);}}) { IsBackground=true, Name="PocketLink Smart Share" }.Start();
  } catch {
   session.Listener.Stop();
   if(current==session) StopReceiving();
   if(session.Certificate!=null) session.Certificate.Dispose();
   Array.Clear(session.Key,0,session.Key.Length);
   status.Text="Could not start receiving. Check the selected network and port 49826.";
  }
 }
 public void StopReceiving() {
  var session=current; current=null;
  if(session!=null) {
   session.Stopped=true; session.Listener.Stop();
   lock(session.Gate) { if(session.Client!=null) session.Client.Close(); }
  }
  var image=qr.Image; qr.Image=null; qr.Visible=false; if(image!=null) image.Dispose();
  start.Enabled=true; stop.Enabled=false; status.Text="Receiving is off.";
 }

 internal static string Hex(byte[] bytes) { return BitConverter.ToString(bytes).Replace("-",""); }
 void Notify(Session session, string message, string received=null) {
  try { BeginInvoke(new Action(() => {
   if (current!=session) return; status.Text=message;
   if(received!=null) { files.Items.Insert(0,received); if(files.Items.Count>100)files.Items.RemoveAt(100); }
  })); } catch(InvalidOperationException) {}
 }
 void Listen(Session session) {
  while(!session.Stopped) {
   TcpClient peer;
   try { peer=session.Listener.AcceptTcpClient(); }
   catch(SocketException) { break; }
   catch(InvalidOperationException) { break; }
   lock(session.Gate) { if(session.Stopped) { peer.Close(); break; } session.Client=peer; }
   using(peer) {
    try {
     if (session.Allow==null || !session.Allow(((IPEndPoint)peer.Client.RemoteEndPoint).Address)) continue;
     peer.ReceiveTimeout=20000; peer.SendTimeout=20000;
     Notify(session,"Connecting to phone…");
     using(var secure=new SslStream(peer.GetStream(),false)) {
      secure.ReadTimeout=20000; secure.WriteTimeout=20000;
      secure.AuthenticateAsServer(session.Certificate,false,SslProtocols.Tls12,false);
      Receive(secure,session.Key,folder,()=>session.Stopped,(i,count,name)=>Notify(session,"Receiving "+i+" of "+count+"…",name));
     }
     Notify(session,"Transfer complete. Files are saved to the received folder.");
    } catch(Exception ex) {
     if (!(ex is IOException || ex is CryptographicException || ex is ArgumentException || ex is SocketException
            || ex is UnauthorizedAccessException || ex is ObjectDisposedException || ex is AuthenticationException)) throw;
     if (!session.Stopped) Notify(session,"Transfer stopped. Any completed files were kept. Rescan or retry.");
    } finally { lock(session.Gate) { if(session.Client==peer)session.Client=null; } }
   }
  }
 }
 internal static void Receive(Stream stream, byte[] secret, string folder, Func<bool> stopped, Action<int,int,string> received) {
   var from=new ShareWire(stream); var to=from;
   if (!ShareWire.Equal(from.Read(),secret)) throw new IOException("Pairing failed");
   to.Write(Encoding.ASCII.GetBytes("HELLO"));
   var info=from.Read(); if(info.Length!=1 || info[0]<1 || info[0]>20)throw new IOException("Invalid file count");
   long total=0;
   for(int i=0;i<info[0];i++) {
    byte[] metadata=from.Read();
    if(metadata.Length<2 || metadata.Length>241 || metadata[0]!=1)throw new IOException("Invalid filename record");
    string name=SafeName(new UTF8Encoding(false,true).GetString(metadata,1,metadata.Length-1));
    string id=Guid.NewGuid().ToString("N");
    string stage=Path.Combine(folder,id+".partial");
    string save=Path.Combine(folder,id.Substring(0,12)+"-"+name);
    bool completed=false;
    try {
     long length=0;
     using(var file=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      for(;;) {
       byte[] record=from.Read();
       if(record.Length==1 && record[0]==3)break;
       if(record.Length<2 || record[0]!=2)throw new IOException("Invalid file record");
       length+=record.Length-1; total+=record.Length-1;
       if(length>256L*1024*1024 || total>512L*1024*1024)throw new IOException("File limit exceeded");
       file.Write(record,1,record.Length-1);
      }
     }
     if(stopped()) throw new IOException("Receiving stopped");
     File.Move(stage,save); completed=true;
     received(i+1,info[0],name);
     to.Write(new byte[]{4});
    } finally { if(!completed)try { File.Delete(stage); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
   }
 }
 internal static string SafeName(string value) {
  var name=new StringBuilder();
  foreach(char c in value) {
   if(name.Length>=88)break;
   name.Append(char.IsLetterOrDigit(c) || c==' ' || c=='.' || c=='-' || c=='_' ? c : '_');
  }
  var result=name.ToString().Trim(' ','.');
  return result.Length==0 ? "received-file" : result;
 }
}

internal sealed class ShareWire {
 const int Max=65537;
 readonly Stream stream;
 public ShareWire(Stream value) { stream=value; }
 public void Write(byte[] value) {
  if(value.Length<1 || value.Length>Max)throw new IOException("Bad data length");
  byte[] h=new byte[4]; for(int i=0;i<4;i++)h[i]=(byte)(value.Length>>(24-8*i));
  stream.Write(h,0,4);stream.Write(value,0,value.Length);stream.Flush();
 }
 public byte[] Read() {
  var header=ReadExact(4);
  int len=(header[0]<<24)|(header[1]<<16)|(header[2]<<8)|header[3];
  if(len<1 || len>Max)throw new IOException("Invalid frame length");
  return ReadExact(len);
 }
 byte[] ReadExact(int count) {
  var b=new byte[count]; int at=0;
  while(at<count) { int n=stream.Read(b,at,count-at); if(n<=0)throw new EndOfStreamException(); at+=n; }
  return b;
 }
 public static byte[] RandomBytes(int length) { var b=new byte[length]; using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b); return b; }
 public static bool Equal(byte[] a,byte[] b) {
  if(a.Length!=b.Length)return false; int d=0;for(int i=0;i<a.Length;i++)d|=a[i]^b[i];return d==0;
 }
}
