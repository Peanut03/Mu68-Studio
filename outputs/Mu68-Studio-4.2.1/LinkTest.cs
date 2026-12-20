using System;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Linq;
namespace Mu68Calibration {
 static class HardwareImage {
  public static string Digest(byte[] b){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","");}
 }
 class Test {
  static void Ok(bool b){if(!b)throw new Exception("link assertion");}
  static void Main(){
   var p=Process.Start(new ProcessStartInfo("mock.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true});
   try{
    Func<string,string> io=frame=>{p.StandardInput.WriteLine(frame);return p.StandardOutput.ReadLine();};
    var k=Enumerable.Range(1,32).Select(v=>(byte)v).ToArray();
    using(var c=new SecureChannel()){
     foreach(string cmd in new[]{"!GET","!USB","!AXES","!KEYS","!MOUSE","!TRAVEL","!SAVE","!SETX 2","P","R","O","!RAMP","!CAPS","!TEST",":D1234",new string('F',1800)})Ok(io(cmd)=="silent");
     Ok(io("mode")=="player");
     try{c.Start(new byte[32],io);throw new Exception("forged session");}catch(CryptographicException){}
     string hello="",packet="",answer="";
     c.Start(k,x=>{hello=x;return io(x);});
     string cfg=c.Exchange("!GET",x=>{packet=x;answer=io(x);return answer;});
     Ok(cfg.StartsWith("STICKS3 CFG ")&&cfg.Length>550&&!answer.Contains("CFG")&&!packet.Contains("GET"));
     Ok(io(packet)=="silent"&&io("O")=="silent"&&io("mode")=="player");
     Ok(c.Exchange("!AXES",io).StartsWith("STICKS3 AXES "));
     Ok(c.Exchange("O",x=>{
      string bad=x.Substring(0,x.Length-1)+(x.EndsWith("0")?"1":"0");
      Ok(io(bad)=="silent"&&io("mode")=="player");return io(x);
     }).Contains("OBSERVER"));
     Ok(io("P")=="silent"&&io("mode")=="obs");
     Ok(c.Exchange("P",io).Contains("PLAYER"));
     Ok(c.Exchange("!SETX 2 "+cfg.Substring(12),io)==cfg);
     Ok(io("drop")=="silent"&&io(packet)=="silent");
     Ok(io(hello).StartsWith(":B")&&io(packet)=="silent");
     c.Start(k,io);Ok(c.Exchange("!SAVE",io).Contains("ERR SET_FIRST"));
     Ok(c.Exchange("!RAMP",io).Contains("RAMP 2"));
     try{c.Exchange("!AXES",x=>answer);throw new Exception("forged response");}catch(CryptographicException){}
     c.Start(k,io);Ok(io("idle")=="silent");
     try{c.Exchange("!GET",io);throw new Exception("idle");}catch(CryptographicException){}
     c.Start(k,io);for(int i=0;i<700;i++)Ok(c.Exchange("!AXES",io).StartsWith("STICKS3 AXES "));
     Console.WriteLine("PASS encrypted cross-language mock, wrong key, plaintext silent, tamper, replay, reconnect, timeout, save latch, config and 700 replies");
    }
   }finally{p.StandardInput.Close();p.WaitForExit(3000);p.Dispose();}
  }
 }
}
