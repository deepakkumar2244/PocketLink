using System;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

internal static class PocketTls {
 internal static X509Certificate2 NewCertificate() {
  using(var rsa=RSA.Create()){
   rsa.KeySize=2048;
   var req=new CertificateRequest("CN=PocketLink",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
   req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
   req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
   using(var certificate=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2),DateTimeOffset.UtcNow.AddDays(30))){
    var pfx=certificate.Export(X509ContentType.Pfx);
    try{return new X509Certificate2(pfx,(string)null,X509KeyStorageFlags.UserKeySet);}
    finally{Array.Clear(pfx,0,pfx.Length);}
   }
  }
 }
 internal static string Pin(X509Certificate cert){
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(cert.GetRawCertData())).Replace("-","");
 }
 internal static SslStream Accept(TcpClient client,X509Certificate2 certificate){
  var tls=new SslStream(client.GetStream(),false);
  try{tls.AuthenticateAsServer(certificate,false,SslProtocols.Tls12,false);return tls;}
  catch{tls.Dispose();throw;}
 }
 internal static SslStream Connect(TcpClient client,string pin){
  var tls=new SslStream(client.GetStream(),false,(sender,cert,chain,errors)=>cert!=null&&String.Equals(Pin(cert),pin,StringComparison.Ordinal));
  try{tls.AuthenticateAsClient("PocketLink",null,SslProtocols.Tls12,false);return tls;}
  catch{tls.Dispose();throw;}
 }
}
