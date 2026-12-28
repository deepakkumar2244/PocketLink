package com.pocketaudiorelay.receiver;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Intent;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.SystemClock;
import android.media.AudioAttributes;
import android.media.AudioFormat;
import android.media.AudioFocusRequest;
import android.media.AudioManager;
import android.media.AudioTrack;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.io.*;
import java.nio.charset.StandardCharsets;
import javax.net.ssl.SSLHandshakeException;
import javax.net.ssl.SSLSocket;

public class Relay extends Service {
 static volatile String state="Disconnected";
 static volatile boolean active;
 private final Object lock=new Object();
 private final Handler main=new Handler(Looper.getMainLooper());
 private Socket socket;
 private Thread worker;
 private volatile boolean stopping;
 private static final class Terminal extends IOException { Terminal(String message){super(message);} }

 @Override public IBinder onBind(Intent i){return null;}
 @Override public int onStartCommand(Intent i,int flags,int id){
  if(i==null||"stop".equals(i.getAction())){cancel();stopSelf();return START_NOT_STICKY;}
  if(worker!=null)return START_NOT_STICKY;
  Pairing pair=Pairing.decode(i.getStringExtra("pair"));
  if(pair==null){stopSelf();return START_NOT_STICKY;}
  NotificationManager manager=getSystemService(NotificationManager.class);
  manager.createNotificationChannel(new NotificationChannel("relay","PC audio",NotificationManager.IMPORTANCE_LOW));
  PendingIntent open=PendingIntent.getActivity(this,1,new Intent(this,Main.class),PendingIntent.FLAG_IMMUTABLE);
  PendingIntent disconnect=PendingIntent.getService(this,2,new Intent(this,Relay.class).setAction("stop"),PendingIntent.FLAG_IMMUTABLE);
  startForeground(10,new Notification.Builder(this,"relay").setSmallIcon(android.R.drawable.ic_media_play)
    .setContentTitle("PocketLink").setContentText("PC audio • automatic reconnect").setContentIntent(open).setOngoing(true)
    .addAction(android.R.drawable.ic_media_pause,"Disconnect",disconnect).build());
  active=true;state="Connecting…";
  worker=new Thread(()->runRelay(pair),"PocketLink audio");worker.start();
  return START_NOT_STICKY;
 }
 private void runRelay(Pairing pair){
  int n=0;
  String finished="Disconnected";
  while(!stopping){
   Socket tcp=new Socket();
   synchronized(lock){if(stopping){close(tcp);break;}socket=tcp;}
   boolean[] validStream={false};
   try(Socket managed=tcp){play(managed,pair,validStream);}
   catch(Terminal e){finished=e.getMessage();break;}
   catch(SSLHandshakeException e){
    if(ShareTransport.isPinFailure(e)){finished="PC identity changed. Scan the current PC QR.";break;}
   }
   catch(IOException e){/* Link dropped or playback route rebuilding. */}
   catch(RuntimeException e){finished="Phone audio could not start. Try connecting again.";break;}
   finally{synchronized(lock){if(socket==tcp)socket=null;}}
   if(stopping)break;
   if(validStream[0])n=0;
   long delay=Math.min(15000L,1000L<<Math.min(n,4));
   if(n<4)n++;
   update("Reconnecting • keep Windows sharing on the same network");
   try{Thread.sleep(delay);}catch(InterruptedException e){break;}
  }
  final String message=finished;
  main.post(()->{if(!stopping){state=message;active=false;stopSelf();}});
 }
 private void play(Socket tcp,Pairing pair,boolean[] validStream)throws IOException {
  tcp.connect(new InetSocketAddress(pair.host,pair.port),4000);
  tcp.setSoTimeout(6500);tcp.setTcpNoDelay(true);
  try(SSLSocket s=(SSLSocket)ShareTransport.pinnedFactory(ShareTransport.hex(pair.pin)).createSocket(tcp,pair.host,pair.port,true)){
   s.setEnabledProtocols(new String[]{"TLSv1.2"});s.startHandshake();
   s.getOutputStream().write((pair.code+"\n").getBytes(StandardCharsets.US_ASCII));
   InputStream in=new BufferedInputStream(s.getInputStream(),4096);
   String hello=line(in);
   if(hello.equals("PLA1 DENIED"))throw new Terminal("Pairing ended. Scan the current PC QR.");
   if(!hello.matches("PLA1 [0-9]{4,6} [12]"))throw new Terminal("Not a compatible PocketLink audio server.");
   String[] parts=hello.split(" ");int rate=Integer.parseInt(parts[1]),channels=Integer.parseInt(parts[2]);
   if(rate<8000||rate>192000)throw new Terminal("Unsupported audio sample rate.");
   int mask=channels==2?AudioFormat.CHANNEL_OUT_STEREO:AudioFormat.CHANNEL_OUT_MONO;
   int min=AudioTrack.getMinBufferSize(rate,mask,AudioFormat.ENCODING_PCM_16BIT);
   if(min<=0)throw new Terminal("Phone cannot play this sample rate.");
   AudioAttributes attrs=new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA)
       .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build();
   AudioTrack track=new AudioTrack.Builder().setAudioAttributes(attrs)
       .setAudioFormat(new AudioFormat.Builder().setEncoding(AudioFormat.ENCODING_PCM_16BIT)
       .setSampleRate(rate).setChannelMask(mask).build()).setBufferSizeInBytes(Math.max(min,(rate/20)*channels*2))
       .setTransferMode(AudioTrack.MODE_STREAM).build();
   AudioManager audio=getSystemService(AudioManager.class);
   AudioSelector selector=new AudioSelector(audio,attrs);
   try{
    if(track.getState()!=AudioTrack.STATE_INITIALIZED)throw new IOException("Media output unavailable.");
    update("Connected: waiting for PC audio");
    byte[] buf=new byte[4096];int align=channels*2,residue=0;
    while(!stopping&&!tcp.isClosed()){
     int read=in.read(buf,residue,buf.length-residue);if(read<0)return;
     int total=read+residue,size=total-total%align;
     if(size>0)validStream[0]=true; // The TLS connection is healthy even when playback is paused.
     if(selector.select(track,buf,size)){
      long progress=SystemClock.elapsedRealtime();
      for(int at=0;at<size&&!stopping&&selector.hasFocus();){
       int written=track.write(buf,at,size-at,AudioTrack.WRITE_NON_BLOCKING);
       if(written<0 || SystemClock.elapsedRealtime()-progress>2500)throw new IOException("Media output interrupted.");
       if(written==0){try{Thread.sleep(5);}catch(InterruptedException e){return;}}
       else {at+=written;progress=SystemClock.elapsedRealtime();}
      }
      if(!selector.hasFocus())selector.pause(track);
     }
     residue=total-size;if(residue>0)System.arraycopy(buf,size,buf,0,residue);
    }
   }finally{
    try{selector.pause(track);}finally{
     selector.releaseFocus();
     try{track.release();}catch(RuntimeException ignored){}
    }
   }
  }catch(java.security.GeneralSecurityException e){throw new Terminal("Could not start secure audio.");}
 }
 // A focus change affects only playback. The socket always drains fresh samples, so we never replay a backlog.
 private final class AudioSelector {
  private static final int NONE=0, HEARD=1, SUSPENDED=2, LOST=3;
  private final AudioManager audio;
  private final AudioAttributes attrs;
  private final AudioSwitchTiming timing=new AudioSwitchTiming();
  private AudioFocusRequest request;
  private volatile int focus=NONE;
  private int generation;
  private boolean playing;

  AudioSelector(AudioManager audio,AudioAttributes attrs){this.audio=audio;this.attrs=attrs;}

  private synchronized boolean requestFocus(){
   if(focus==HEARD)return true; // An asynchronous regain can arrive during this read.
   if(request!=null)releaseFocus();
   final int token=++generation;
   // Set before requesting; a queued loss callback cannot be overwritten by a later "granted" store.
   focus=HEARD;
   request=new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN_TRANSIENT)
    .setAudioAttributes(attrs).setWillPauseWhenDucked(true)
    .setOnAudioFocusChangeListener(change->focusChanged(token,change),main).build();
   if(audio.requestAudioFocus(request)!=AudioManager.AUDIOFOCUS_REQUEST_GRANTED){
    generation++;request=null;focus=NONE;
   }
   return focus==HEARD;
  }
  private synchronized void focusChanged(int token,int change){
   if(token!=generation||request==null||focus==LOST)return;
   if(change==AudioManager.AUDIOFOCUS_GAIN)focus=HEARD;
   else if(change==AudioManager.AUDIOFOCUS_LOSS)focus=LOST;
   else if(change==AudioManager.AUDIOFOCUS_LOSS_TRANSIENT||change==AudioManager.AUDIOFOCUS_LOSS_TRANSIENT_CAN_DUCK)focus=SUSPENDED;
  }
  void releaseFocus(){
   AudioFocusRequest old;
   synchronized(this){generation++;old=request;request=null;focus=NONE;}
   if(old!=null)audio.abandonAudioFocusRequest(old);
  }
  boolean hasFocus(){return focus==HEARD;}
  void pause(AudioTrack track){
   if(!playing)return;
   track.pause();
   track.flush();
   playing=false;
  }
  boolean select(AudioTrack track,byte[] pcm,int bytes){
   long now=SystemClock.elapsedRealtime();
   boolean activePc=timing.pcActive(pcm,bytes,now);
   boolean freshPcStart=timing.takeFreshPcStart();
   if(!activePc){
    pause(track);releaseFocus();
    update("Connected: waiting for PC audio");
    return false;
   }
   if(audio.getMode()!=AudioManager.MODE_NORMAL){
    pause(track);releaseFocus();timing.resetLocal(now);
    update("Connected: phone audio has priority");
    return false;
   }
   if(!hasFocus()){
    pause(track);
    if(focus==LOST){releaseFocus();timing.resetLocal(now);}
    if(focus==SUSPENDED&&!freshPcStart){
     update("Connected: phone audio has priority");
     return false; // Retain the request until Android grants focus back or PC audio goes quiet.
    }
    // Check only with our own track paused, so isMusicActive does not see the relay itself.
    boolean phoneActive=audio.getMode()!=AudioManager.MODE_NORMAL||audio.isMusicActive();
    boolean quiet=timing.mayRequest(phoneActive,now);
    if(!freshPcStart&&!quiet){
     update("Connected: waiting to play PC audio");
     return false;
    }
    // A new PC burst gets exactly one chance to take focus, even with phone media playing.
    // Do not keep requesting if the phone wins focus during this same burst.
    timing.attempted(now);
    if(!requestFocus()){
     update("Connected: phone audio has priority");
     return false;
    }
   }
   if(!playing){
    // A call or a new local focus owner may have arrived while the request was being processed.
    if(stopping||!hasFocus())return false;
    if(audio.getMode()!=AudioManager.MODE_NORMAL){
     releaseFocus();timing.resetLocal(now);
     update("Connected: phone audio has priority");
     return false;
    }
    track.play();
    playing=true;
    update("Connected: playing PC audio");
   }
   return hasFocus();
  }
 }
 static String line(InputStream in)throws IOException {
  ByteArrayOutputStream b=new ByteArrayOutputStream();
  for(int i=0;i<64;i++){
   int c=in.read();if(c<0)throw new EOFException();if(c==10)return b.toString("US-ASCII");
   if(c<32||c>126)throw new Terminal("Unexpected server response.");b.write(c);
  }
  throw new Terminal("Unexpected server response.");
 }
 private void update(String message){synchronized(lock){if(!stopping)state=message;}}
 private static void close(Socket s){if(s!=null)try{s.close();}catch(IOException ignored){}}
 private void cancel(){
  synchronized(lock){stopping=true;close(socket);socket=null;if(active)state="Disconnected";active=false;}
  if(worker!=null)worker.interrupt();
 }
 @Override public void onDestroy(){cancel();stopForeground(STOP_FOREGROUND_REMOVE);super.onDestroy();}
}
