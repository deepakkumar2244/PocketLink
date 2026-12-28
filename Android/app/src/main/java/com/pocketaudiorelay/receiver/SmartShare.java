package com.pocketaudiorelay.receiver;

import android.app.Activity;
import android.content.ClipData;
import android.content.Intent;
import android.database.Cursor;
import android.graphics.Typeface;
import android.net.Uri;
import android.os.Bundle;
import android.provider.OpenableColumns;
import android.widget.*;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.*;
import java.util.regex.*;
import javax.net.ssl.SSLSocket;

public final class SmartShare extends Activity {
 static final int SCAN=45, PICK=46;
 static final int FILES=20;
 static final long FILE_LIMIT=256L*1024*1024, BATCH_LIMIT=512L*1024*1024;
 private static final Pattern CODE=Pattern.compile("PARS1\\|([0-9.]{7,15})\\|49826\\|([0-9A-F]{64})\\|([0-9A-F]{64})");
 private static Peer last;
 private TextView status;
 private Button select, scan;
 private volatile Socket socket;
 private volatile boolean sending;
 private volatile boolean cancelled;
 private static final class Peer{
  final String host; final byte[] pin,key;
  Peer(String h,byte[] p,byte[] k){host=h;pin=p;key=k;}
 }
 private static Peer decode(String payload){
  if(payload==null||payload.length()>160)return null;
  Matcher m=CODE.matcher(payload);
  if(!m.matches()||!Pairing.privateIP(m.group(1)))return null;
  return new Peer(m.group(1),ShareTransport.hex(m.group(2)),ShareTransport.hex(m.group(3)));
 }
 static boolean isShareCode(String payload){return decode(payload)!=null;}

 @Override public void onCreate(Bundle saved){
  PocketStyle ui=new PocketStyle(this);super.onCreate(saved);
  LinearLayout page=ui.content();
  ui.add(page,ui.label("PocketLink",19,ui.brandText,true),0);
  LinearLayout nav=ui.row();nav.setBackground(ui.tile(ui.nav,0,16));nav.setPadding(ui.dp(4),ui.dp(4),ui.dp(4),ui.dp(4));
  Button back=ui.button("Audio",0), tab=ui.button("Smart Share",1);
  tab.setSelected(true);tab.setContentDescription("Smart Share, current page");
  ui.weight(nav,back,0);ui.weight(nav,tab,4);ui.add(page,nav,16);
  LinearLayout card=ui.card(page,16);
  ui.add(card,ui.label("Smart Share",26,ui.text,true),0);
  ui.add(card,ui.label("Send photos, videos or files to your PC on the same private network.",15,ui.secondary,false),4);
  status=ui.label("",14,ui.text,true);
  status.setBackground(ui.tile(ui.inset,0,12));status.setPadding(ui.dp(12),ui.dp(11),ui.dp(12),ui.dp(11));
  status.setAccessibilityLiveRegion(android.view.View.ACCESSIBILITY_LIVE_REGION_POLITE);ui.add(card,status,14);
  scan=ui.button("Scan Smart Share QR",1);ui.add(card,scan,14);
  Button gallery=ui.button("Choose photos or videos",0);ui.add(card,gallery,8);
  select=ui.button("Choose files",0);ui.add(card,select,8);
  LinearLayout info=ui.card(page,14);ui.add(info,ui.label("Before you send",16,ui.text,true),0);
  ui.add(info,ui.label("On Windows, open Smart Share and start receiving. Pair with that QR, not the Audio QR. You can select up to 20 files per batch.",14,ui.secondary,false),6);
  scan.setOnClickListener(v->{if(!sending)startActivityForResult(new Intent(this,Scan.class).putExtra("share",true),SCAN);});
  select.setOnClickListener(v->pick(false));
  gallery.setOnClickListener(v->pick(true));
  back.setOnClickListener(v->finish());
  status.setText(last==null?"Not paired. Scan the Smart Share QR on your PC.":"Paired. Choose one or more files, or scan a new QR.");
 }
 private void pick(boolean media){
  if(sending)return;
  if(last==null){status.setText("Scan the PC's Smart Share QR first.");return;}
  Intent intent=new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE);
  intent.setType("*/*");intent.putExtra(Intent.EXTRA_ALLOW_MULTIPLE,true);
  if(media)intent.putExtra(Intent.EXTRA_MIME_TYPES,new String[]{"image/*","video/*"});
  try{startActivityForResult(intent,PICK);}catch(android.content.ActivityNotFoundException e){status.setText("No file picker is available.");}
 }
 @Override protected void onActivityResult(int request,int result, Intent data){
  super.onActivityResult(request,result,data);
  if(request==SCAN && data!=null && data.getBooleanExtra("cameraDenied",false)){
   status.setText("Camera permission is required to pair Smart Share.");return;
  }
  if(result!=RESULT_OK || data==null || sending)return;
  if(request==SCAN){
   Peer peer=decode(data.getStringExtra("payload"));
   if(peer!=null){last=peer;status.setText("Paired. Choose one or more files to send.");}
  } else if(request==PICK && last!=null) {
   Set<Uri> unique=new LinkedHashSet<>();
   ClipData clip=data.getClipData();
   if(clip!=null){
    if(clip.getItemCount()>FILES){status.setText("Choose up to 20 files at a time.");return;}
    for(int i=0;i<clip.getItemCount();i++)unique.add(clip.getItemAt(i).getUri());
   } else if(data.getData()!=null)unique.add(data.getData());
   unique.remove(null);if(unique.isEmpty())return;
   for(Uri uri:unique) if(!"content".equals(uri.getScheme())){status.setText("Choose files through the Android picker.");return;}
   Peer peer=last; sending=true; cancelled=false;status.setText("Connecting to your PC…");
   new Thread(()->transfer(peer,new ArrayList<>(unique)),"PocketLink Smart Share").start();
  }
 }
 private String name(Uri uri){
  try(Cursor q=getContentResolver().query(uri,new String[]{OpenableColumns.DISPLAY_NAME},null,null,null)){
   if(q!=null&&q.moveToFirst()&&!q.isNull(0)){
    String value=q.getString(0);
    if(value!=null&&!value.isEmpty()){
     int end=Math.min(60,value.codePointCount(0,value.length()));
     return value.substring(0,value.offsetByCodePoints(0,end));
    }
   }
  } catch(RuntimeException ignored){}
  return "received-file";
 }
 private void update(String message){runOnUiThread(()->{if(!isFinishing()&&!isDestroyed())status.setText(message);});}
 private void transfer(Peer peer,List<Uri> items){
  int completed=0;
  try(SSLSocket connection=(SSLSocket)ShareTransport.pinnedFactory(peer.pin).createSocket()){
   socket=connection;
   if(cancelled)throw new InterruptedIOException();
   connection.setEnabledProtocols(new String[]{"TLSv1.2"});
   connection.connect(new InetSocketAddress(peer.host,ShareTransport.PORT),6000);
   connection.setSoTimeout(20000);connection.startHandshake();
   try(DataOutputStream out=new DataOutputStream(connection.getOutputStream());DataInputStream in=new DataInputStream(connection.getInputStream())){
    ShareTransport.write(out,peer.key,peer.key.length);
    if(!MessageDigest.isEqual(ShareTransport.HELLO,ShareTransport.read(in)))throw new IOException("Invalid PC response");
    ShareTransport.write(out,new byte[]{(byte)items.size()},1);
    byte[] buf=new byte[ShareTransport.MAX_FRAME];long total=0;
    for(Uri uri:items){
     if(cancelled)throw new InterruptedIOException();
     String filename=name(uri);
     byte[] encoded=filename.getBytes(StandardCharsets.UTF_8), meta=new byte[encoded.length+1];
     meta[0]=1;System.arraycopy(encoded,0,meta,1,encoded.length);
     update("Sending "+(completed+1)+" of "+items.size()+": "+filename);
     try(InputStream file=getContentResolver().openInputStream(uri)){
      if(file==null)throw new IOException("File could not be opened");
      ShareTransport.write(out,meta,meta.length);
      buf[0]=2;long length=0;int n;
      while((n=file.read(buf,1,buf.length-1))!=-1){
       if(cancelled)throw new InterruptedIOException();
       if(n==0)continue;
       length+=n;total+=n;
       if(length>FILE_LIMIT||total>BATCH_LIMIT)throw new IOException("Selected files are too large");
       ShareTransport.write(out,buf,n+1);
      }
     }
     ShareTransport.write(out,new byte[]{3},1);
     byte[] ack=ShareTransport.read(in);if(ack.length!=1||ack[0]!=4)throw new IOException("PC did not save the file");
     completed++;
    }
    update("Sent "+completed+" file"+(completed==1?"":"s")+". Open the received folder on your PC.");
   }
  }catch(Exception e){
   if(!cancelled) update("Sent "+completed+" of "+items.size()+". "+("Selected files are too large".equals(e.getMessage())?
    "Limit: 256 MB per file and 512 MB total.":
    "Check that PC receiving is on and both devices are on the same private network. Scan a fresh QR if needed."));
  }finally{socket=null;sending=false;}
 }
 @Override protected void onDestroy(){
  cancelled=true;Socket connection=socket;if(connection!=null)try{connection.close();}catch(IOException ignored){}
  super.onDestroy();
 }
}
