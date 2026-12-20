using System;
using System.IO;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;
using Microsoft.Win32.SafeHandles;
namespace Mu68Calibration {
 sealed partial class HardwareInfo {
  internal UsbOptions Values;
  internal string Detail;
  internal string ReadClassCode;
  [DllImport("cfgmgr32.dll")]static extern uint CM_Get_Parent(out uint parent,uint child,uint flags);
  [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern uint CM_Get_Device_IDW(uint node,StringBuilder buffer,uint len,uint flags);
  [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern uint CM_Get_Device_Interface_ListW(ref Guid cls,string id,[Out]char[] buffer,uint count,uint flags);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFileW(string name,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool DeviceIoControl(SafeFileHandle handle,uint code,byte[] input,int size,[Out]byte[] output,int capacity,out int bytes,IntPtr ov);
  static void Expect(bool ok){if(!ok)throw new InvalidDataException("USB 描述符不匹配");}
  // USB_DESCRIPTOR_REQUEST, always GET_DESCRIPTOR on the selected parent port.
  static byte[] Descriptor(SafeFileHandle hub,uint port,int kind,int index,int size){
   var input=new byte[12+size];var output=new byte[input.Length];int n;
   BitConverter.GetBytes(port).CopyTo(input,0);input[4]=128;input[5]=6;input[6]=(byte)index;input[7]=(byte)kind;
   if(kind==3){input[8]=9;input[9]=4;}
   input[10]=(byte)size;input[11]=(byte)(size>>8);
   if(!DeviceIoControl(hub,0x220410,input,input.Length,output,output.Length,out n,IntPtr.Zero))throw new Win32Exception();
   Expect(n>=14&&output[13]==kind);return output.Skip(12).Take(n-12).ToArray();
  }
  static string UsbString(SafeFileHandle hub,uint port,int index){
   var b=Descriptor(hub,port,3,index,114);Expect(b.Length>=b[0]&&b[0]>=2&&b[0]%2==0);
   return Encoding.Unicode.GetString(b,2,b[0]-2);
  }
  void ReadUsb(string id){
   try{
    uint dev,parent,type,size=4;var address=new byte[4];
    var key=new Key{fmt=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),pid=30};
    Expect(CM_Locate_DevNodeW(out dev,id,0)==0);
    Expect(CM_Get_DevNode_PropertyW(dev,ref key,out type,address,ref size,0)==0&&size==4);
    uint port=BitConverter.ToUInt32(address,0);Expect(port>0&&port<256);
    Expect(CM_Get_Parent(out parent,dev,0)==0);
    var parentId=new StringBuilder(512);Expect(CM_Get_Device_IDW(parent,parentId,512,0)==0);
    var cls=new Guid("f18a0e88-c30c-11d0-8815-00a0c906bed8");var path=new char[2048];
    Expect(CM_Get_Device_Interface_ListW(ref cls,parentId.ToString(),path,(uint)path.Length,0)==0&&path[0]!=0);
    using(var hub=CreateFileW(new string(path).Split('\0')[0],0x40000000,3,IntPtr.Zero,3,0,IntPtr.Zero)){
     if(hub.IsInvalid)throw new Win32Exception();
     var d=Descriptor(hub,port,1,0,18);
     Expect(d.Length==18&&BitConverter.ToUInt16(d,8).ToString("X4")+":"+BitConverter.ToUInt16(d,10).ToString("X4")==Pair&&d[16]!=0);
     Expect(UsbString(hub,port,d[16])==Serial);
     ReadClassCode=d[4].ToString("X2")+"/"+d[5].ToString("X2")+"/"+d[6].ToString("X2");
     var o=new UsbOptions{Maker=UsbString(hub,port,d[14]),Name=UsbString(hub,port,d[15]),Revision=d[13].ToString("X2")+d[12].ToString("X2")};
     o.Vid=Pair.Substring(0,4);o.Pid=Pair.Substring(5);
     o.ReadClass(d,0);
     var current=Descriptor(hub,port,2,0,115);var other=Descriptor(hub,port,7,0,115);
     // The CDC bulk endpoint has 512-byte packets at high speed and 64 at full speed.
     int p=0;
     while(p+7<=current.Length&&!(current[p]==7&&current[p+1]==5&&current[p+2]==3)){Expect(current[p]>=2);p+=current[p];}
     Expect(p+7<=current.Length);bool fast=current[p+5]==2;
     o.ReadPair(fast?other:current,fast?current:other);
     Expect(o.Error()==null&&(Controller==null||Controller.StartsWith(o.Layout)));
     Product=o.Name;Revision=o.Revision;Values=o;Detail=fast?"高速 USB":"全速 USB";
    }
   }catch(Exception e){Detail=e.Message;}
  }
 }
}
