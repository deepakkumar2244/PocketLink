using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed class ScreenToolsTab : Panel {
 string executable;
 Process session;
 readonly Timer watcher=new Timer{Interval=500};
 readonly Label status;
 readonly Button choose,start,stop;
 readonly CheckBox allowInput;
 internal ScreenToolsTab(){
  BackColor=SystemColors.Window;
  var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};Controls.Add(scroll);
  var p=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=1,Padding=new Padding(20)};
  scroll.Controls.Add(p);
  var heading=new Label{Text="Android screen over USB",Font=new Font("Segoe UI",18,FontStyle.Bold),AutoSize=true};
  Add(p,heading);
  Add(p,TextLine("View your phone in a separate scrcpy window. Use a USB data cable and approve USB debugging on your phone."));
  var link=new LinkLabel{Text="Download scrcpy from its official GitHub",AutoSize=true};
  link.LinkClicked+=(s,e)=>OpenUrl("https://github.com/Genymobile/scrcpy/releases");Add(p,link);
  choose=new Button{Text="Select scrcpy.exe",AutoSize=true};choose.Click+=Choose;Add(p,choose);
  allowInput=new CheckBox{Text="Allow mouse and keyboard control",AutoSize=true};Add(p,allowInput);
  var row=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
  start=new Button{Text="Open phone screen",AutoSize=true};stop=new Button{Text="Stop",AutoSize=true};
  start.Click+=Start;stop.Click+=Stop;row.Controls.Add(start);row.Controls.Add(stop);Add(p,row);
  status=TextLine("Extract the Windows ZIP, then select scrcpy.exe.");
  Add(p,status);
  watcher.Tick+=delegate{
   if(session==null||!session.HasExited)return;
   var result=session.ExitCode;Forget();
   status.Text=result==0?"Screen session ended.":"Screen unavailable. Check the USB cable, phone authorization and that only one USB Android device is connected.";
  };
  Add(p,TextLine("No wireless debugging, audio forwarding, or automatic clipboard sync is enabled. This is not an extended Windows monitor."));
  var rdp=new LinkLabel{Text="Microsoft guide: Access a PC from Android",AutoSize=true};
  rdp.LinkClicked+=(s,e)=>OpenUrl("https://learn.microsoft.com/en-us/windows-app/get-started-connect-devices-desktops-apps?pivots=remote-pc");Add(p,rdp);
  SetButtons();
 }
 static void Add(TableLayoutPanel p,Control c){int i=p.RowCount++;p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.Controls.Add(c,0,i);}
 static Label TextLine(string message){return new Label{Text=message,AutoSize=true,MaximumSize=new Size(420,0),Padding=new Padding(0,4,0,8)};}
 void OpenUrl(string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(System.ComponentModel.Win32Exception){status.Text="Could not open your browser.";}}
 void SetButtons(){choose.Enabled=allowInput.Enabled=session==null;start.Enabled=session==null&&executable!=null;stop.Enabled=session!=null;}
 void Choose(object sender,EventArgs e){
  using(var dlg=new OpenFileDialog{Title="Choose scrcpy.exe from the official Windows ZIP",Filter="scrcpy.exe|scrcpy.exe",CheckFileExists=true,RestoreDirectory=true}){
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   string path=Path.GetFullPath(dlg.FileName),folder=Path.GetDirectoryName(path);
   if(Path.GetPathRoot(path).StartsWith("\\\\",StringComparison.Ordinal)||!String.Equals(Path.GetFileName(path),"scrcpy.exe",StringComparison.OrdinalIgnoreCase)
     ||!File.Exists(Path.Combine(folder,"adb.exe"))||!File.Exists(Path.Combine(folder,"scrcpy-server"))){
    status.Text="Choose a locally extracted scrcpy package with adb.exe and scrcpy-server alongside it.";return;
   }
   executable=path;status.Text="Ready. Connect one USB phone and approve the PC.";SetButtons();
  }
 }
 void Start(object sender,EventArgs e){
  if(session!=null||executable==null)return;
  try{
   string folder=Path.GetDirectoryName(executable);
   var info=new ProcessStartInfo(executable){UseShellExecute=false,WorkingDirectory=folder,
    Arguments="--select-usb --no-audio --no-clipboard-autosync --window-title=\"PocketLink - Android screen\""+(allowInput.Checked?"":" --no-control")};
   foreach(var key in new[]{"ADB_SERVER_SOCKET","ANDROID_ADB_SERVER_ADDRESS","ANDROID_ADB_SERVER_PORT","ANDROID_SERIAL","ADB_TRACE"})info.EnvironmentVariables.Remove(key);
   info.EnvironmentVariables["ADB"]=Path.Combine(folder,"adb.exe");
   info.EnvironmentVariables["SCRCPY_SERVER_PATH"]=Path.Combine(folder,"scrcpy-server");
   session=Process.Start(info);
   if(session==null)throw new InvalidOperationException();
   watcher.Start();status.Text=allowInput.Checked?"Opening the scrcpy window with mouse and keyboard control.":"Opening a view-only scrcpy window.";
  }catch(Exception){Forget();status.Text="Could not open scrcpy. Check that the official ZIP was fully extracted.";}
  SetButtons();
 }
 void Stop(object sender,EventArgs e){CloseSession();status.Text="Closing the scrcpy window…";}
 void CloseSession(){try{if(session!=null&&!session.HasExited&&!session.CloseMainWindow())session.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
 void Forget(){watcher.Stop();if(session!=null)session.Dispose();session=null;SetButtons();}
 protected override void Dispose(bool disposing){
  if(disposing){watcher.Dispose();CloseSession();if(session!=null){session.Dispose();session=null;}}
  base.Dispose(disposing);
 }
}
