using System;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
namespace Mu68Calibration {
 internal static class AccountKey {
  static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mu68 Studio","pairing-v1");
  static readonly string FileName=Path.Combine(Folder,"studio.dpapi");
  internal static byte[] Random(){
   var v=new byte[32];using(var gen=RandomNumberGenerator.Create())gen.GetBytes(v);return v;
  }
  internal static byte[] Read(bool create){
   if(!File.Exists(FileName)){
    if(!create)throw new InvalidOperationException("当前 Windows 账户没有配对密钥。请在配对账户下打开 Studio，或重新生成加密固件并烧录。");
    Directory.CreateDirectory(Folder);
    byte[] fresh=Random();
    try{
     var blob=ProtectedData.Protect(fresh,null,DataProtectionScope.CurrentUser);
     using(var f=new FileStream(FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(blob,0,blob.Length);
    }finally{Array.Clear(fresh,0,fresh.Length);}
   }
   var key=ProtectedData.Unprotect(File.ReadAllBytes(FileName),null,DataProtectionScope.CurrentUser);
   if(key.Length!=32||Array.TrueForAll(key,b=>b==0))throw new CryptographicException("配对密钥损坏。");
   return key;
  }
 }
 // Load only the native code embedded in this executable, from a verified absolute path.
 static class NativeCrypto {
  [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]static extern IntPtr LoadLibraryExW(string path,IntPtr reserved,uint flags);
  [DllImport("kernel32.dll",ExactSpelling=true,SetLastError=true)]static extern IntPtr GetProcAddress(IntPtr module,string name);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]internal delegate void Kdf([Out]byte[] hash,ulong size,byte[] key,ulong keySize,byte[] input,ulong inputSize);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]internal delegate void Seal([Out]byte[] cipher,[Out]byte[] mac,byte[] key,byte[] nonce,IntPtr ad,ulong adSize,byte[] plain,ulong size);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]internal delegate int Open([Out]byte[] plain,byte[] mac,byte[] key,byte[] nonce,IntPtr ad,ulong adSize,byte[] cipher,ulong size);
  internal static readonly Kdf Hash;
  internal static readonly Seal Lock;
  internal static readonly Open Unlock;
  static NativeCrypto(){
   byte[] lib;
   using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("MuCrypto64.dll"))
   using(var m=new MemoryStream()){s.CopyTo(m);lib=m.ToArray();}
   string hash=HardwareImage.Digest(lib);
   var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mu68 Studio","native",hash);
   Directory.CreateDirectory(folder);
   string path=Path.Combine(folder,"MuCrypto64.dll");
   if(!File.Exists(path))using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(lib,0,lib.Length);
   using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(HardwareImage.Digest(File.ReadAllBytes(path))!=hash)throw new CryptographicException("加密组件校验失败。");
    var h=LoadLibraryExW(path,IntPtr.Zero,0x800);
    if(h==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
    Hash=(Kdf)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h,"crypto_blake2b_keyed"),typeof(Kdf));
    Lock=(Seal)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h,"crypto_aead_lock"),typeof(Seal));
    Unlock=(Open)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h,"crypto_aead_unlock"),typeof(Open));
   }
  }
 }
 sealed class SecureChannel:IDisposable {
  byte[] session;
  ulong counter;
  readonly Stopwatch idle=new Stopwatch();
  static byte[] Join(params byte[][] data){
   int n=0;foreach(var x in data)n+=x.Length;
   var result=new byte[n];int offset=0;foreach(var x in data){x.CopyTo(result,offset);offset+=x.Length;}return result;
  }
  static byte[] Hash(byte[] key,char domain,params byte[][] data){
   var bytes=Join(new[]{(byte)domain},Join(data));var output=new byte[32];
   NativeCrypto.Hash(output,32,key,32,bytes,(ulong)bytes.Length);return output;
  }
  static string Frame(char kind,byte[] body){return ":"+kind+BitConverter.ToString(body).Replace("-","");}
  static byte[] Decode(string text,char kind){
   if(text==null||text.Length<36||text.Length>1570||text[0]!=':'||text[1]!=kind||(text.Length&1)!=0)
    throw new CryptographicException("加密帧无效。");
   var data=new byte[(text.Length-2)/2];
   for(int i=0;i<data.Length;i++)data[i]=Convert.ToByte(text.Substring(2+2*i,2),16);
   return data;
  }
  internal void Start(byte[] key,Func<string,string> exchange){
   Dispose();
   var client=AccountKey.Random();
   var response=Decode(exchange(Frame('H',Join(client,Hash(key,'H',client)))),'B');
   if(response.Length!=64)throw new CryptographicException("设备握手长度无效。");
   var board=new byte[32];Array.Copy(response,board,32);
   var proof=Hash(key,'B',client,board);
   int delta=0;for(int i=0;i<32;i++)delta|=proof[i]^response[i+32];
   if(delta!=0)throw new CryptographicException("无法验证板子密钥。");
   session=Hash(key,'S',client,board);counter=1;idle.Restart();
  }
  byte[] Nonce(char direction){
   var v=new byte[24];v[0]=(byte)direction;BitConverter.GetBytes(counter).CopyTo(v,16);return v;
  }
  internal string Exchange(string command,Func<string,string> exchange){
   try{
    if(session==null||counter==ulong.MaxValue||idle.ElapsedMilliseconds>=20000){
     var k=AccountKey.Read(false);try{Start(k,exchange);}finally{Array.Clear(k,0,k.Length);}
    }
    var plain=Encoding.ASCII.GetBytes(command);
    if(plain.Length==0||plain.Length>=768)throw new InvalidDataException("请求过长。");
    var mac=new byte[16];var cipher=new byte[plain.Length];
    NativeCrypto.Lock(cipher,mac,session,Nonce('Q'),IntPtr.Zero,0,plain,(ulong)plain.Length);
    Array.Clear(plain,0,plain.Length);
    var reply=Decode(exchange(Frame('D',Join(mac,cipher))),'D');
    Array.Copy(reply,mac,16);cipher=new byte[reply.Length-16];Array.Copy(reply,16,cipher,0,cipher.Length);
    var clear=new byte[cipher.Length];
    if(NativeCrypto.Unlock(clear,mac,session,Nonce('A'),IntPtr.Zero,0,cipher,(ulong)cipher.Length)!=0)
      throw new CryptographicException("响应认证失败。");
    ++counter;idle.Restart();
    var line=Encoding.ASCII.GetString(clear).TrimEnd('\r','\n');Array.Clear(clear,0,clear.Length);return line;
   }catch{Dispose();throw;}
  }
  public void Dispose(){if(session!=null)Array.Clear(session,0,session.Length);session=null;counter=0;idle.Reset();}
 }
}
