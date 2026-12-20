using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Mu68Calibration
{
    sealed partial class Studio
    {
        // Local preview and board monitoring draw the same output state.
        sealed class ControllerView : FrameworkElement
        {
            internal int Bits, Hat=-1, X=512, Y=512, Z=512, Rz=512;
            internal bool LT, RT;
            internal bool Down(int id) { return (Bits & (1 << (id-1))) != 0; }
            internal bool Direction(int degrees)
            {
                if (Hat<0) return false;
                int delta=Math.Abs(degrees-Hat);
                return delta<=45 || delta==315;
            }
            internal void Show(int x, int y, int z, int rz, int bits, int hat, bool lt, bool rt)
            {
                if (X==x && Y==y && Z==z && Rz==rz && Bits==bits && Hat==hat && LT==lt && RT==rt) return;
                X=x; Y=y; Z=z; Rz=rz; Bits=bits; Hat=hat; LT=lt; RT=rt;
                InvalidateVisual();
            }
            internal void Clear() { Show(512,512,512,512,0,-1,false,false); }

            static Brush Fade(string top,string bottom,double degrees=90)
            {
                var b=new LinearGradientBrush(C(top).Color,C(bottom).Color,degrees);
                b.Freeze(); return b;
            }
            static Geometry PathData(string shape)
            {
                var g=Geometry.Parse(shape); g.Freeze(); return g;
            }
            static Pen Stroke(Brush b, double w=1)
            {
                var p=new Pen(b,w){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                p.Freeze();return p;
            }
            static readonly Brush Edge=C("152431"),Dark=C("0F1E2A"),Slate=C("344A5D"),Glow=C("39F5CF"),Mint=C("1BD8B5"),Light=C("CBD9E4"),
                Case=Fade("435B70","24384A"),Sides=Fade("293F52","172837"),Rubber=Fade("2D4254","152532"),
                Ring=Fade("667F93","334858"),Cap=Fade("405567","293B4C"),Active=Fade("70FFE2","15DDBA"),
                Shine=C("1DFFFFFF"),Haze=C("283BEECA"),Soft=C("140B2234"),Shade=C("5205121F"),ShadowFill=C("050F293B"),ShadowEdge=C("030F293B");
            static readonly Brush[] Letter={C("85EFAC"),C("FF8687"),C("73C6FF"),C("FFD263")};
            static readonly Typeface Font=new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
            static readonly Geometry Shell=PathData(
                "M 310,110 Q 400,116 490,110 L 602,112 C 671,114 694,189 718,279 "+
                "C 746,389 761,462 714,479 C 672,495 643,449 613,410 Q 598,390 574,390 "+
                "L 226,390 Q 202,390 187,410 C 157,449 128,495 86,479 C 39,462 54,389 82,279 "+
                "C 106,189 129,114 198,112 Z");
            static readonly Geometry Face=PathData(
                "M 310,110 Q 400,116 490,110 L 602,112 C 659,115 686,172 685,214 "+
                "C 683,262 645,289 615,323 Q 589,350 578,382 L 222,382 "+
                "Q 211,350 185,323 C 155,289 117,262 115,214 C 114,172 141,115 198,112 Z");
            static readonly Geometry Trigger=PathData("M 166,79 L 177,37 Q 180,21 198,18 L 241,13 Q 259,11 264,28 L 279,70 Z");
            static readonly Geometry Shoulder=PathData("M 130,151 Q 129,89 161,79 Q 210,63 286,65 Q 307,66 309,81 L 310,115 L 199,128 Q 156,132 130,151 Z");
            static readonly Geometry Arm=PathData("M -16,-53 Q -16,-56 -12,-56 L 12,-56 Q 16,-56 16,-53 L 16,-19 L 0,-4 L -16,-19 Z");
            static readonly Geometry Arrow=PathData("M -7,-35 L 0,-42 L 7,-35 Z");
            static readonly Geometry ViewIcon=PathData("M -6,-2 L 9,-2 9,8 -6,8 Z M -9,3 L -11,3 -11,-7 4,-7 4,-5");
            static readonly Geometry MenuIcon=PathData("M -9,-6 L 9,-6 M -9,0 L 9,0 M -9,6 L 9,6");
            static readonly Geometry Mark=PathData("M -10,7 L -10,-7 -1,2 8,-7 8,7");
            static readonly Geometry TopTrim=PathData("M 305,110 L 327,130 Q 337,139 350,139 L 450,139 Q 463,139 473,130 L 495,110 Q 400,114 305,110 Z");
            static readonly Geometry Grip=PathData("M 83,286 Q 136,307 169,376 Q 178,393 181,412");
            static readonly Geometry GripEdge=PathData("M 92,285 Q 140,304 174,374 Q 183,391 186,405");

            readonly Dictionary<string,FormattedText> labels=new Dictionary<string,FormattedText>();
            void Label(DrawingContext d, string s, double x, double y, int size, Brush brush)
            {
                string k=s+"|"+size+"|"+brush.GetHashCode();
                FormattedText text;
                if(!labels.TryGetValue(k,out text)){
                    text=new FormattedText(s,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,Font,size,brush,1.0);
                    labels.Add(k,text);
                }
                d.DrawText(text,new Point(x-text.Width/2,y-text.Height/2));
            }
            static void Circle(DrawingContext d, double x, double y, double r, Brush fill, Brush edge=null, double w=1)
            {
                d.DrawEllipse(fill,edge==null?null:Stroke(edge,w),new Point(x,y),r,r);
            }
            static void Block(DrawingContext d, double x,double y,double width,double height,double radius,Brush color)
            {
                d.DrawRoundedRectangle(color,null,new Rect(x-width/2,y-height/2,width,height),radius,radius);
            }
            static void Side(DrawingContext d,bool flip)
            {
                d.PushTransform(new MatrixTransform(flip?-1:1,0,0,1,flip?800:0,0));
            }
            void Upper(DrawingContext d,bool right)
            {
                bool trigger=right?RT:LT, shoulder=Down(right?6:5);
                Side(d,right);
                if(trigger)d.DrawGeometry(null,Stroke(Haze,12),Trigger);
                d.DrawGeometry(trigger?Active:Rubber,Stroke(trigger?Mint:Edge,2),Trigger);
                if(shoulder)d.DrawGeometry(null,Stroke(Haze,11),Shoulder);
                d.DrawGeometry(shoulder?Active:Cap,Stroke(shoulder?Mint:Edge,2),Shoulder);
                d.Pop();
                Label(d,right?"RT":"LT",right?578:222,42,20,trigger?Dark:White);
                Label(d,right?"RB":"LB",right?578:222,90,20,shoulder?Dark:White);
            }
            void Stick(DrawingContext d,double x,double y,int a,int b,int id)
            {
                bool click=Down(id), moved=a!=512||b!=512;
                Circle(d,x,y+2,64,Soft,Shine,2);
                Circle(d,x,y,62,Dark,Edge,3);
                Circle(d,x,y,56,Rubber,moved?Glow:Slate,moved?4:2);
                for(int j=0;j<4;j++){
                    d.PushTransform(new RotateTransform(j*90,x,y));
                    d.DrawLine(Stroke(moved?Glow:Light,2),new Point(x,y-53),new Point(x,y-48));
                    d.Pop();
                }
                // The movement rim and the LS/RS click use separate indicators.
                x+=Norm(a)*19; y+=Norm(b)*19;
                Circle(d,x,y+4,42,Shade);
                Circle(d,x,y,40,click?Active:Ring,click?Glow:Edge,2);
                Circle(d,x,y,34,click?Active:Cap,click?Mint:Shine,1.5);
                Circle(d,x,y,30,null,click?White:Edge,1);
                Label(d,id==9?"LS":"RS",x,y,17,click?Dark:White);
            }
            void FaceButton(DrawingContext d,double x,double y,int id)
            {
                bool on=Down(id); Brush c=Letter[id-1];
                Circle(d,x,y+2,29,Dark,Shine,1);
                if(on)Circle(d,x,y,31,Haze,c,3);
                Circle(d,x,y,25,on?c:Cap,on?White:Slate,on?2.5:1.5);
                Circle(d,x,y,23,null,Shine);
                Label(d,"ABXY"[id-1].ToString(),x,y-1,25,on?Dark:c);
            }
            void Aux(DrawingContext d,int id,double x)
            {
                bool on=Down(id);
                Circle(d,x,211,22,Dark,Shine);
                Circle(d,x,210,19,on?Active:Cap,on?Glow:Slate,2);
                d.PushTransform(new TranslateTransform(x,210));
                d.DrawGeometry(null,Stroke(on?Dark:White,2.1),id==7?ViewIcon:MenuIcon);
                d.Pop();
                Label(d,id==7?"View":"Menu",x,248,14,on?Glow:Light);
            }
            void DirectionPad(DrawingContext d)
            {
                d.PushTransform(new TranslateTransform(307,321));
                Circle(d,0,1,63,Rubber,Shine,2);
                Circle(d,0,0,59,null,Dark,1);
                for(int j=0;j<4;j++){
                    bool on=Direction(90*j);
                    d.PushTransform(new RotateTransform(90*j));
                    d.DrawGeometry(on?Active:Cap,Stroke(on?Glow:Dark,2),Arm);
                    d.DrawGeometry(on?Dark:Light,null,Arrow);
                    d.Pop();
                }
                d.Pop();
            }
            void Extras(DrawingContext d)
            {
                if((Bits&~1023)==0)return;
                var ids=new List<int>();
                for(int i=11;i<=32;i++)if(Down(i))ids.Add(i);
                int rows=(ids.Count+7)/8;
                if(rows==1)Label(d,"扩展按钮",400,420,14,Muted);
                for(int i=0;i<ids.Count;i++){
                    double x=400+(i%8-(Math.Min(8,ids.Count-(i/8)*8)-1)*.5)*39;
                    double y=rows==1?452:445+(i/8-(rows-1)*.5)*31;
                    Block(d,x,y,35,27,7,Teal);
                    Label(d,ids[i].ToString(),x,y,15,White);
                }
            }
            protected override void OnRender(DrawingContext d)
            {
                d.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
                double scale=Math.Min(ActualWidth/800,ActualHeight/510);
                if(scale<=0)return;
                d.PushTransform(new MatrixTransform(scale,0,0,scale,(ActualWidth-800*scale)/2,(ActualHeight-510*scale)/2));
                for(int i=5;i>0;i--){
                    d.PushTransform(new TranslateTransform(0,3+i*1.6));
                    d.DrawGeometry(ShadowFill,Stroke(ShadowEdge,i*3),Shell);
                    d.Pop();
                }
                Upper(d,false); Upper(d,true);
                d.DrawGeometry(Sides,Stroke(Edge,2),Shell);
                d.DrawGeometry(Case,Stroke(Edge,1.5),Face);
                for(int i=0;i<2;i++){
                    Side(d,i==1);
                    d.DrawGeometry(null,Stroke(Edge,2),Grip);
                    d.DrawGeometry(null,Stroke(Shine,1),GripEdge);
                    d.Pop();
                }
                d.DrawGeometry(Rubber,Stroke(Edge,1),TopTrim);
                Block(d,400,125,48,4,2,Mint);
                Circle(d,400,174,25,Dark,Shine,2);
                Circle(d,400,174,22,Rubber,Slate);
                d.PushTransform(new TranslateTransform(401,174));
                d.DrawGeometry(null,Stroke(Glow,3.4),Mark);d.Pop();
                Aux(d,7,341); Aux(d,8,459);
                Stick(d,215,216,X,Y,9); Stick(d,493,321,Z,Rz,10);
                DirectionPad(d);
                FaceButton(d,585,270,1); FaceButton(d,639,216,2);
                FaceButton(d,531,216,3); FaceButton(d,585,162,4);
                Extras(d);
                d.Pop();
            }
        }
    }
}
