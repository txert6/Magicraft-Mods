using System;
using System.Collections.Generic;
using Magicraft.ChoiceShop.UnityUI;
class ModalSmoke {
 static int assertions;
 static void Must(bool ok,string s){assertions++;if(!ok)throw new Exception(s);}
 static void SameClosePaths(){
  foreach(string path in new[]{"close button","escape","scope changed","disabled","destroyed","failed UI start"}){
   int ours=0, external=0;
   var lease=ShopPauseLease.Acquire(()=>ours++,()=>ours==1,()=>ours--);
   external=1;
   var seen=new List<string>();
   ModalCleanup.Run(()=>seen.Add("c"),()=>seen.Add("h"),()=>seen.Add("f"),()=>{lease.Dispose();seen.Add("r");},null);
   lease.Dispose();
   Must(String.Join("",seen)=="chfr"&&ours==0&&external==1,path);
  }
 }
 static void Main(){
  SameClosePaths();
  int released=0;
  Must(ShopPauseLease.Acquire(()=>{},()=>false,()=>released++)==null&&released==1,"failed start cleans owner");
  try{ShopPauseLease.Acquire(()=>{throw new ArgumentException();},()=>true,()=>released++);throw new Exception("did not preserve exception");}
  catch(ArgumentException){Must(released==2,"partially acquired pause released");}
  for(int mask=0;mask<16;mask++){
   int seen=0,errors=0;Action[] steps=new Action[4];
   for(int i=0;i<4;i++){int j=i;steps[i]=()=>{seen|=1<<j;if((mask&(1<<j))!=0){errors++;throw new Exception("cleanup");}};}
   int logs=0;ModalCleanup.Run(steps[0],steps[1],steps[2],steps[3],e=>{logs++;throw new Exception("logger");});
   Must(seen==15&&logs==errors,"hide/selection/cancel/release exceptions do not skip owned cleanup: "+mask);
  }
  Console.WriteLine("Shop pause lifecycle: "+assertions+" checks, no game launched.");
 }
}