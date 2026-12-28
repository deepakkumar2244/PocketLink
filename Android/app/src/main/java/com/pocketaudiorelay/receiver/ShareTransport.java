package com.pocketaudiorelay.receiver;

import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.security.cert.*;
import javax.net.ssl.*;

final class ShareTransport {
 static final int PORT=49826;
 static final int MAX_FRAME=65537;
 static final byte[] HELLO="HELLO".getBytes(StandardCharsets.US_ASCII);

 static SSLSocketFactory pinnedFactory(byte[] certificateSha256) throws GeneralSecurityException {
  if(certificateSha256==null || certificateSha256.length!=32)throw new IllegalArgumentException("Invalid TLS pin");
  final byte[] pin=certificateSha256.clone();
  X509TrustManager trust=new X509TrustManager(){
   public X509Certificate[] getAcceptedIssuers(){return new X509Certificate[0];}
   public void checkClientTrusted(X509Certificate[] chain,String auth) throws CertificateException {throw new CertificateException("Client certificates not supported");}
   public void checkServerTrusted(X509Certificate[] chain,String auth) throws CertificateException {
    if(chain==null || chain.length==0)throw new CertificateException("No server certificate");
    try{
     // The expected SHA-256 pin comes from the QR scanned on the user's PC.
     // DNS names are intentionally not used for this direct local connection.
     if(!MessageDigest.isEqual(pin,MessageDigest.getInstance("SHA-256").digest(chain[0].getEncoded())))
      throw new CertificateException("Wrong PC certificate");
    } catch(NoSuchAlgorithmException e){throw new CertificateException(e);}
   }
  };
  SSLContext tls=SSLContext.getInstance("TLSv1.2");
  tls.init(null,new TrustManager[]{trust},null);
  return tls.getSocketFactory();
 }

 static boolean isPinFailure(Throwable error) {
  while(error!=null){if(error instanceof CertificateException)return true;error=error.getCause();}
  return false;
 }

 static byte[] hex(String value) {
  if(value==null || !value.matches("[0-9A-F]{64}"))throw new IllegalArgumentException("Expected 32-byte hex value");
  byte[] b=new byte[32];
  for(int i=0;i<b.length;i++) b[i]=(byte)Integer.parseInt(value.substring(i*2,i*2+2),16);
  return b;
 }

 static void write(DataOutputStream out,byte[] data,int length) throws IOException {
  if(length<1 || length>MAX_FRAME || length>data.length)throw new IOException("Invalid frame length");
  out.writeInt(length);out.write(data,0,length);out.flush();
 }

 static byte[] read(DataInputStream in) throws IOException {
  int n=in.readInt(); if(n<1 || n>MAX_FRAME)throw new IOException("Invalid frame length");
  byte[] b=new byte[n];in.readFully(b);return b;
 }
}
