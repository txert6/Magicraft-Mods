// Original two-layer pixel art. World and ledger use the same drawing, with independent origins.
using System;
using UnityEngine;
namespace Magicraft.ChoiceShop.UnityUI {
 internal sealed class CounterArt {
  const int N=112,Ink=0x20172c;
  readonly Color32[] rgba=new Color32[N*N];
  static Color32 ColorOf(int c,int a=255){return new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,(byte)a);}
  void Dot(int x,int y,int c,int alpha=255){
   if(x<0||x>=N||y<0||y>=N)return;
   rgba[(N-1-y)*N+x]=ColorOf(c,alpha);
  }
  void Line(int x,int y,int x1,int y1,int c,int width=1){
   int n=Math.Max(1,Math.Max(Math.Abs(x1-x),Math.Abs(y1-y)));
   for(int i=0;i<=n;i++){
    int u=x+(int)Math.Round((x1-x)*i/(float)n),v=y+(int)Math.Round((y1-y)*i/(float)n);
    for(int a=0;a<width;a++)for(int b=0;b<width;b++)Dot(u+a-width/2,v+b-width/2,c);
   }
  }
  void Oval(int x,int y,int rx,int ry,int c,int alpha=255){
   for(int v=-ry;v<=ry;v++){
    int d=(int)Math.Round(rx*Math.Sqrt(1-v*v/(double)(ry*ry)));
    for(int u=-d;u<=d;u++)Dot(x+u,y+v,c,alpha);
   }
  }
  void Jewel(int x,int y,int w,int h,int c){
   for(int b=-h;b<=h;b++){
    int radius=w*(h-Math.Abs(b))/h;for(int i=-radius;i<=radius;i++)Dot(x+i,y+b,c);
   }
  }
  void Star(int x,int y,int n,int color){
   Jewel(x,y,n/2,n/2,color);Line(x,y-n,x,y+n,color);Line(x-n+1,y,x+n-1,y,color);Dot(x,y,0xffffff);
  }
  void Plinth(int y,int w,int h,int depth,bool gilded){
   Oval(56,y+depth,w+2,h+2,Ink);Oval(56,y,w+2,h+2,Ink);
   for(int x=-w;x<=w;x++){
    int v=(int)Math.Round(h*Math.Sqrt(1-x*x/(double)(w*w)));
    int shade=x<-w*.88||x>w*.81?0:x<-w*.49?3:x<-w*.18?2:x<w*.32?1:0;
    int c=gilded?(shade==3?0xffd582:shade==2?0xc98546:shade==1?0x9a5838:0x663449):
     (shade==3?0x675478:shade==2?0x483956:shade==1?0x352c4a:0x292137);
    Line(56+x,y+v,56+x,y+v+depth,c);Dot(56+x,y+v+depth,gilded?0x6e3e37:Ink);
    if(!gilded&&x%15==0)Line(56+x,y+v,56+x,y+v+depth,Ink,2);
   }
   Oval(56,y,w,h,gilded?0xffd184:0x827097);Oval(56,y-1,w-3,h-1,gilded?0xca8348:0x554261);
   Oval(56,y-1,w-5,h-2,0x302540);
  }
  void Pedestal(){
   Oval(56,92,54,17,0x0c081c,85);Oval(56,92,49,15,0x0b0819,132);
   Plinth(84,46,13,8,false);Plinth(83,45,13,3,true);Plinth(77,39,12,9,false);
   Plinth(73,38,11,3,true);Oval(56,72,32,9,0x143245);Oval(56,72,28,8,0x298084);
   Oval(56,72,25,7,0x55e0ca);Oval(56,72,22,6,0x264759);Oval(56,72,17,5,0x44a9a6);
   Oval(56,72,12,3,0x8effec);
   for(int s=-1;s<=1;s+=2){
    int x=56+s*32;
    Line(x,77,x+s*6,62,Ink,9);Line(x+s*6,62,x+s*4,54,Ink,7);
    Line(x,77,x+s*6,62,0xb4693e,6);Line(x+s*6,62,x+s*4,54,0xffd17b,4);
    Line(x-1,75,x+s*5-1,62,0xffd481,2);
    Jewel(x+s*4,55,6,10,Ink);Jewel(x+s*4,55,4,7,0xedaf5e);Jewel(x+s*4,55,2,4,0x7dffec);
    int pk=56+26*s;
    Jewel(pk,88,7,9,Ink);Jewel(pk,88,5,7,0xcf8743);Jewel(pk,88,3,5,0x4c3047);
    Line(pk-2,86,pk,83,0xffdf83);Jewel(pk,88,1,3,0x63e8d8);
    Line(56+12*s,87,56+18*s,90,0xbb7443,2);Line(56+18*s,90,56+21*s,87,0xffca69,2);
    Jewel(56+39*s,91,3,4,0x211829);Jewel(56+39*s,91,1,2,0xffd683);
   }
   Jewel(56,91,14,14,Ink);Jewel(56,91,11,11,0xb46941);Jewel(56,90,10,10,0xffcb6a);
   Jewel(56,91,8,8,0x342842);Jewel(56,91,5,6,0x24898f);Jewel(55,89,3,4,0x6dffdf);Dot(54,88,0xfff3b8);
  }
  void Crystal(){
   for(int r=39;r>=29;r--)Oval(56,36,r,r,0x49dac3,(40-r)*5);
   // Brass half-orbit and faceted sea-glass lens.
   Oval(56,36,29,29,Ink);Oval(56,36,27,27,0x5b3a44);Oval(56,35,26,26,0xe7a05c);
   Oval(56,35,24,25,0x152638);
   int[] shades={0x173143,0x1b445b,0x1d5b72,0x237e86,0x209c9a,0x37c6b0,0x68e3c3,0xb7ffd9};
   for(int y=-23;y<=23;y++)for(int x=-23;x<=23;x++){
    int d=x*x+y*y;if(d>529)continue;
    double z=Math.Sqrt(529-d);
    int a=(int)((z*.64-0.36*x-0.55*y+3)/3.7);
    if(x>0&&y>5)a--;
    if(y>3&&d>335)a+=(d>447?5:2);
    if(d>455&&y<-2)a+=2;
    Dot(56+x,35+y,shades[Math.Max(0,Math.Min(7,a))]);
   }
   Line(35,28,40,19,0xacffeb,2);Line(39,20,46,15,0xe1fff2,2);
   Oval(43,23,4,3,0xeafffa);Oval(48,18,2,2,0xf1ffdf);Dot(46,27,0xb7ffe6);
   Line(69,50,75,43,0x91f9d9,2);Line(66,53,70,50,0x65f4cd,2);
   // A small merchant's star stamped into a floating token.
   Jewel(56,37,15,18,0x175260);Jewel(56,36,13,16,0x322139);
   Jewel(56,36,11,14,0xc88440);Jewel(56,35,10,13,0xffdf88);
   Jewel(56,36,8,10,0x7e4a42);Jewel(56,37,7,9,0xbf7640);
   Star(56,36,7,0xfff3ad);Line(52,26,48,31,0xffffc9);
   foreach(int s in new[]{-1,1}){
    int x=56+s*28;Jewel(x,37,5,8,Ink);Jewel(x,37,3,6,0xfbb965);Jewel(x,36,1,3,0xffed96);
   }
   Star(22,23,5,0xffd67b);Star(89,14,4,0x94ffdf);Star(93,43,3,0xffedbd);Star(14,41,2,0xa6ffeb);
  }
  internal static Sprite Make(bool orb,out Texture2D tex){
   var a=new CounterArt();if(orb)a.Crystal();else a.Pedestal();
   tex=new Texture2D(N,N,TextureFormat.RGBA32,false);tex.filterMode=FilterMode.Point;tex.wrapMode=TextureWrapMode.Clamp;
   tex.SetPixels32(a.rgba);tex.Apply(false,true);
   return Sprite.Create(tex,new Rect(0,0,N,N),new Vector2(.5f,.19f),76f,0,SpriteMeshType.FullRect);
  }
 }
}
