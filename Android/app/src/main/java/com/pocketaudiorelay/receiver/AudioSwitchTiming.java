package com.pocketaudiorelay.receiver;

final class AudioSwitchTiming {
 static final long PC_HANGOVER_MS=900L, PHONE_QUIET_MS=650L, RETRY_MS=750L, FRESH_PC_GAP_MS=2000L;
 private boolean freshPcStart;
 private long pcAt=-1, quietSince=-1, requestAfter;

 boolean pcActive(byte[] pcm,int bytes,long now){
  freshPcStart=false;
  for(int at=0;at+1<bytes;at+=2){
   short sample=(short)((pcm[at]&255)|(pcm[at+1]<<8));
   if(sample>8||sample< -8){freshPcStart=pcAt<0||now-pcAt>=FRESH_PC_GAP_MS;pcAt=now;break;}
  }
  return pcAt>=0&&now-pcAt<PC_HANGOVER_MS;
 }

 boolean takeFreshPcStart(){boolean result=freshPcStart;freshPcStart=false;return result;}

 boolean mayRequest(boolean localMedia,long now){
  if(localMedia){quietSince=-1;return false;}
  if(quietSince<0)quietSince=now;
  return now-quietSince>=PHONE_QUIET_MS&&now>=requestAfter;
 }

 void resetLocal(long now){quietSince=-1;requestAfter=now+RETRY_MS;}
 void attempted(long now){requestAfter=now+RETRY_MS;}
}
