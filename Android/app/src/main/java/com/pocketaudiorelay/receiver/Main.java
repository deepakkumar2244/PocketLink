package com.pocketaudiorelay.receiver;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.view.Gravity;
import android.view.View;
import android.widget.*;

public class Main extends Activity {
 private static final int AUDIO_SCAN=41;
 private final Handler timer=new Handler(Looper.getMainLooper());
 private TextView status,chip,host;
 private Button scan,stop,reconnect;
 private String pending;
 private static String lastPairing;
 private PocketStyle ui;

 private final Runnable refresh=new Runnable(){public void run(){
  redraw();
  timer.postDelayed(this,350);
 }};
 private void redraw(){
  String next=Relay.state;
  if(!next.contentEquals(status.getText()))status.setText(next);
  boolean asking=next.startsWith("Connecting")||next.startsWith("Reconnecting");
  boolean linked=Relay.active&&!asking;
  chip.setText(linked?"●  Connected":asking?"●  Connecting":"○  Not connected");
  chip.setTextColor(linked?ui.green:asking?ui.warning:ui.secondary);
  Pairing pair=Pairing.decode(lastPairing);
  host.setText(pair==null?"Scan the Audio QR shown on your PC.":"Paired PC · "+pair.host);
  scan.setEnabled(!Relay.active);stop.setEnabled(Relay.active);
  reconnect.setVisibility(pair!=null&&!Relay.active?View.VISIBLE:View.GONE);
 }
 @Override public void onCreate(Bundle saved){
  ui=new PocketStyle(this);super.onCreate(saved);
  LinearLayout page=ui.content();
  LinearLayout header=ui.row();
  ImageView logo=new ImageView(this);logo.setImageResource(R.drawable.duod_studio);
  logo.setScaleType(ImageView.ScaleType.FIT_CENTER);logo.setContentDescription("DUOD Studio");
  if(ui.dark)logo.setColorFilter(0xfff8fbff);
  header.addView(logo,new LinearLayout.LayoutParams(ui.dp(66),ui.dp(36)));
  TextView name=ui.label("PocketLink",19,ui.text,true);
  LinearLayout.LayoutParams nameLp=new LinearLayout.LayoutParams(0,-2,1);nameLp.setMarginStart(ui.dp(8));header.addView(name,nameLp);
  Button settings=ui.button("⚙",0);settings.setContentDescription("Appearance settings");
  header.addView(settings,new LinearLayout.LayoutParams(ui.dp(48),-2));settings.setOnClickListener(v->ui.settings());
  ui.add(page,header,0);
  LinearLayout nav=ui.row();nav.setBackground(ui.tile(ui.nav,0,16));nav.setPadding(ui.dp(4),ui.dp(4),ui.dp(4),ui.dp(4));
  Button audio=ui.button("Audio",1);audio.setSelected(true);audio.setContentDescription("Audio, current page");
  Button files=ui.button("Smart Share",0);
  ui.weight(nav,audio,0);ui.weight(nav,files,4);ui.add(page,nav,18);
  files.setOnClickListener(v->startActivity(new Intent(this,SmartShare.class)));

  LinearLayout card=ui.card(page,16);
  ui.add(card,ui.label("PC audio",26,ui.text,true),0);
  ui.add(card,ui.label("Listen to your computer through this phone and its earbuds.",15,ui.secondary,false),4);
  LinearLayout session=ui.column();
  session.setBackground(ui.tile(ui.inset,0,14));session.setPadding(ui.dp(12),ui.dp(11),ui.dp(12),ui.dp(11));
  chip=ui.label("○  Not connected",12,ui.secondary,true);ui.add(session,chip,0);
  status=ui.label(Relay.state,16,ui.text,true);status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);ui.add(session,status,4);
  host=ui.label("",13,ui.secondary,false);ui.add(session,host,4);ui.add(card,session,14);
  scan=ui.button("Scan PC QR",1);ui.add(card,scan,14);
  stop=ui.button("Disconnect",2);ui.add(card,stop,8);
  reconnect=ui.button("Reconnect to last PC",0);ui.add(card,reconnect,8);
  LinearLayout switchInfo=ui.card(page,14);
  ui.add(switchInfo,ui.label("Automatic audio switching",16,ui.text,true),0);
  ui.add(switchInfo,ui.label("When a phone app takes audio focus, PC playback pauses without dropping the connection. Switch back to PC audio when the phone goes quiet.",14,ui.secondary,false),7);
  ui.add(page,ui.label("Same private network · Audio over encrypted connection",12,ui.secondary,false),14);

  scan.setOnClickListener(v->startActivityForResult(new Intent(this,Scan.class),AUDIO_SCAN));
  stop.setOnClickListener(v->stopService(new Intent(this,Relay.class)));
  reconnect.setOnClickListener(v->{if(lastPairing!=null)begin(lastPairing);});
  if(saved!=null)pending=null;
  redraw();
 }
 private void begin(String data){
  if(Relay.active||Pairing.decode(data)==null)return;
  lastPairing=data;
  startForegroundService(new Intent(this,Relay.class).putExtra("pair",data));
 }
 @Override protected void onActivityResult(int request,int result,Intent data){
  super.onActivityResult(request,result,data);if(request!=AUDIO_SCAN||data==null)return;
  if(data.getBooleanExtra("cameraDenied",false)){Toast.makeText(this,"Allow camera access to scan the PC QR.",Toast.LENGTH_LONG).show();return;}
  if(result==RESULT_OK){String payload=data.getStringExtra("payload");if(Pairing.decode(payload)!=null)pending=payload;}
 }
 @Override protected void onPostResume(){super.onPostResume();if(pending!=null){String qr=pending;pending=null;begin(qr);}}
 @Override protected void onStart(){super.onStart();timer.post(refresh);}
 @Override protected void onStop(){timer.removeCallbacks(refresh);super.onStop();}
}
