package com.pocketaudiorelay.receiver;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Context;
import android.content.res.ColorStateList;
import android.content.res.Configuration;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.view.Gravity;
import android.view.View;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

final class PocketStyle {
 private static final String FILE="appearance",KEY="theme";
 static final String DARK="dark",LIGHT="light",SYSTEM="system";
 final boolean dark;
 final int background,surface,inset,edge,text,secondary,brand,brandText,green,warning,danger,nav;
 final Activity context;
 PocketStyle(Activity activity){
  context=activity;
  String selected=mode(activity);
  dark=DARK.equals(selected)||(SYSTEM.equals(selected)&&(activity.getResources().getConfiguration().uiMode&Configuration.UI_MODE_NIGHT_MASK)==Configuration.UI_MODE_NIGHT_YES);
  background=pick(0xff111827,0xfff2f6fb);surface=pick(0xff1b2637,0xffffffff);
  inset=pick(0xff263953,0xffeaf2ff);edge=pick(0xff3c4b63,0xffcbd8e8);
  text=pick(0xfff0f5ff,0xff17263e);secondary=pick(0xffbbc9df,0xff475d79);
  brand=pick(0xff2f62db,0xff205ac9);brandText=pick(0xffa8c5ff,0xff164eaf);
  green=pick(0xff66d9a0,0xff166544);warning=pick(0xfff8cb7f,0xff875109);
  danger=pick(0xffffa8a8,0xffa32635);nav=pick(0xff1d293b,0xffdfe8f5);
  activity.setTheme(dark?android.R.style.Theme_Material_NoActionBar:android.R.style.Theme_Material_Light_NoActionBar);
 }
 static String mode(Context c){return c.getSharedPreferences(FILE,Context.MODE_PRIVATE).getString(KEY,DARK);}
 int dp(float n){return Math.round(n*context.getResources().getDisplayMetrics().density);}
 int pick(int d,int l){return dark?d:l;}
 void bars(){
  context.getWindow().setStatusBarColor(background);
  context.getWindow().setNavigationBarColor(background);
  context.getWindow().getDecorView().setSystemUiVisibility(dark?0:View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
 }
 LinearLayout content(){
  bars();
  ScrollView wrap=new ScrollView(context);wrap.setFillViewport(true);wrap.setBackgroundColor(background);
  wrap.setFitsSystemWindows(true);wrap.setClipToPadding(false);
  LinearLayout page=column();page.setPadding(dp(18),dp(14),dp(18),dp(24));
  wrap.addView(page);context.setContentView(wrap);return page;
 }
 LinearLayout column(){LinearLayout l=new LinearLayout(context);l.setOrientation(LinearLayout.VERTICAL);return l;}
 LinearLayout row(){LinearLayout l=new LinearLayout(context);l.setGravity(Gravity.CENTER_VERTICAL);return l;}
 void add(LinearLayout parent,View child,int gap){
  LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,-2);lp.topMargin=dp(gap);parent.addView(child,lp);
 }
 void weight(LinearLayout row,View child,int gap){
  LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(0,-2,1);lp.setMarginStart(dp(gap));row.addView(child,lp);
 }
 TextView label(CharSequence value,int size,int color,boolean bold){
  TextView out=new TextView(context);out.setText(value);out.setTextSize(size);out.setTextColor(color);
  if(bold)out.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));
  out.setLineSpacing(dp(1),1f);return out;
 }
 GradientDrawable tile(int color,int border,int radius){
  GradientDrawable d=new GradientDrawable();d.setColor(color);d.setCornerRadius(dp(radius));
  if(border!=0)d.setStroke(dp(1),border);return d;
 }
 LinearLayout card(LinearLayout parent,int gap){
  LinearLayout box=column();box.setBackground(tile(surface,edge,18));box.setPadding(dp(16),dp(15),dp(16),dp(16));
  add(parent,box,gap);return box;
 }
 Button button(String label,int kind){
  Button b=new Button(context);b.setAllCaps(false);b.setText(label);b.setTextSize(14);
  b.setMinHeight(dp(48));b.setPadding(dp(10),dp(8),dp(10),dp(8));
  b.setStateListAnimator(null);
  int normal=kind==1?Color.WHITE:kind==2?danger:text;
  b.setTextColor(new ColorStateList(new int[][]{{-android.R.attr.state_enabled},{}},new int[]{secondary,normal}));
  int fill=kind==1?brand:kind==2?pick(0xff352838,0xfffff0ef):inset;
  b.setBackground(new RippleDrawable(ColorStateList.valueOf(dark?0x30ffffff:0x240f2e51),tile(fill,kind==1?0:edge,12),null));
  return b;
 }
 void settings(){
  String[] values={DARK,LIGHT,SYSTEM};
  String selected=mode(context);int current=SYSTEM.equals(selected)?2:LIGHT.equals(selected)?1:0;
  new AlertDialog.Builder(context).setTitle("Appearance")
    .setSingleChoiceItems(new String[]{"Dark","Light","Use device theme"},current,(dialog,index)->{
     dialog.dismiss();
     if(!values[index].equals(selected)){
      context.getSharedPreferences(FILE,Context.MODE_PRIVATE).edit().putString(KEY,values[index]).apply();
      context.recreate();
     }
    }).setNegativeButton("Cancel",null).show();
 }
}
