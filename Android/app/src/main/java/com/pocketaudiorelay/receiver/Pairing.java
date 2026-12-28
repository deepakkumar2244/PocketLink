package com.pocketaudiorelay.receiver;

import java.util.regex.Matcher;
import java.util.regex.Pattern;

final class Pairing {
 private static final Pattern PATTERN=Pattern.compile("PLA1\\|([0-9]{1,3}(?:\\.[0-9]{1,3}){3})\\|(49827)\\|([0-9A-F]{64})\\|([0-9A-F]{64})");
 final String host,code,pin;
 final int port;
 Pairing(String host,int port,String code,String pin){this.host=host;this.port=port;this.code=code;this.pin=pin;}
 static boolean privateIP(String host){
  if(host==null)return false;
  String[] p=host.split("\\.",-1);
  if(p.length!=4)return false;
  int[] a=new int[4];
  for(int i=0;i<4;i++){
   if(!p[i].matches("0|[1-9][0-9]{0,2}"))return false;
   a[i]=Integer.parseInt(p[i]);if(a[i]>255)return false;
  }
  return a[0]==10||a[0]==172&&a[1]>=16&&a[1]<=31||a[0]==192&&a[1]==168;
 }
 static Pairing decode(String payload){
  if(payload==null||payload.length()>160)return null;
  Matcher m=PATTERN.matcher(payload);
  if(!m.matches()||!privateIP(m.group(1)))return null;
  return new Pairing(m.group(1),49827,m.group(3),m.group(4));
 }
}
