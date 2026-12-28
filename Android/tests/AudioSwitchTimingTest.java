package com.pocketaudiorelay.receiver;
public final class AudioSwitchTimingTest {
 static void check(boolean result,String name){if(!result)throw new AssertionError(name);}
 public static void main(String[] args){
  AudioSwitchTiming t=new AudioSwitchTiming();
  byte[] quiet={0,0,8,0,(byte)248,(byte)255};
  byte[] loud={0,0,0,(byte)128};
  check(!t.pcActive(quiet,quiet.length,100),"low noise is idle");
  check(!t.pcActive(loud,3,150),"partial sample ignored");
  check(t.pcActive(loud,loud.length,200),"negative full-scale PCM active");
  check(t.pcActive(quiet,quiet.length,1099),"short PCM break stays active");
  check(!t.pcActive(quiet,quiet.length,1100),"sustained silence releases focus");
  check(!t.mayRequest(true,1000),"phone active blocks");
  check(!t.mayRequest(false,1800),"short silence starts debounce");
  check(!t.mayRequest(true,2400),"new phone audio cancels debounce");
  check(!t.mayRequest(false,2450),"debounce restarts");
  check(t.mayRequest(false,3100),"quiet period allows focus request");
  t.attempted(3100);
  check(!t.mayRequest(false,3849),"failed request backoff");
  check(t.mayRequest(false,3850),"backoff expires");
  t.resetLocal(3850);
  check(!t.mayRequest(false,3900),"permanent loss clears quiet history");
  check(t.mayRequest(false,4600),"can recover when phone is quiet");
  AudioSwitchTiming switches=new AudioSwitchTiming();
  check(switches.pcActive(loud,loud.length,100),"first PC onset active");
  check(switches.takeFreshPcStart(),"first PC burst gets one focus attempt");
  check(!switches.takeFreshPcStart(),"PC onset consumed at most once");
  check(switches.pcActive(loud,loud.length,200),"continuous PC still active");
  check(!switches.takeFreshPcStart(),"continuous PC cannot retake focus");
  check(!switches.pcActive(quiet,quiet.length,1400),"brief PC silence releases focus");
  check(switches.pcActive(loud,loud.length,1450),"brief PC gap can resume");
  check(!switches.takeFreshPcStart(),"brief PC gap cannot interrupt active phone audio");
  check(!switches.pcActive(quiet,quiet.length,3450),"genuinely quiet PC");
  check(switches.pcActive(loud,loud.length,3451),"new audible PC");
  check(switches.takeFreshPcStart(),"new genuine PC burst may take focus");
  check(!switches.takeFreshPcStart(),"new onset still one-shot");
  System.out.println("AudioSwitchTimingTest PASS");
 }
}
