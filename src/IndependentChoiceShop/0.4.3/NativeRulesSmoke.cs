using System;
using Magicraft.ChoiceShop.Direct;
class NativeRulesSmoke {
 sealed class S {public S Seal;public S(S x=null){Seal=x;} }
 static int count;
 static void Check(bool b){count++;if(!b)throw new Exception("Check "+count);}
 static bool Valid(S[] a,S[] b,int i,S x,int n){return StagedInsertion.Verify(a,b,i,x,n,s=>s.Seal!=null,s=>s.Seal);}
 static void TestPotion(){
  Check(FirstVacantSlot.Find(null)==-1);
  Check(!FirstVacantSlot.Verify(null,new int[0],3,0));
  Check(!FirstVacantSlot.Verify(new[]{0,0},new[]{0,17},17,1));
  Check(!FirstVacantSlot.Verify(new[]{0,0},new[]{0,0},0,0));
  for(int n=0;n<=8;n++)for(int mask=0;mask<(1<<n);mask++){
   int expected=-1;var before=new int[n];
   for(int i=0;i<n;i++){if((mask&(1<<i))!=0)before[i]=100+i;else if(expected<0)expected=i;}
   Check(FirstVacantSlot.Find(before)==expected);
   if(expected<0){Check(!FirstVacantSlot.Verify(before,before,2,0));continue;}
   var after=(int[])before.Clone();after[expected]=17;Check(FirstVacantSlot.Verify(before,after,17,expected));
   after[expected]=0;Check(!FirstVacantSlot.Verify(before,after,17,expected));after[expected]=17;
   for(int k=0;k<n;k++){if(k==expected)continue;var backup=after[k];after[k]=1009;Check(!FirstVacantSlot.Verify(before,after,17,expected));after[k]=backup;}
  }
 }
 static int Main(){
  var owned=new S();var newSlot=new S();var nativeSeal=new S(newSlot);var existingOwnedSeal=new S(owned);
  var old=new S[]{owned,existingOwnedSeal,null,null,null};var next=new S[]{owned,existingOwnedSeal,newSlot,nativeSeal,null};
  Check(Valid(old,next,2,newSlot,2));Check(!Valid(old,next,2,newSlot,3));Check(!Valid(old,next,2,newSlot,1));
  Check(!Valid(old,next,0,newSlot,2));Check(!Valid(old,next,-1,newSlot,2));Check(!Valid(old,next,5,newSlot,1));
  Check(!Valid(old,next,2,newSlot,0));Check(!Valid(old,next,2,existingOwnedSeal,2));Check(!Valid(old,next,2,newSlot,int.MaxValue));
  Check(!Valid(old,new S[]{owned,existingOwnedSeal,newSlot,new S(owned),null},2,newSlot,2));
  Check(!Valid(old,new S[]{owned,null,newSlot,nativeSeal,null},2,newSlot,2));
  Check(!Valid(old,new S[]{owned,existingOwnedSeal,newSlot,nativeSeal,newSlot},2,newSlot,2));
  int repeated=0;
  for(int n=1;n<=32;n++)for(int i=0;i<n;i++)for(int k=1;k<=n-i;k++){
   var a=new S[n];var b=new S[n];for(int j=0;j<n;j++)if(j<i||j>=i+k)a[j]=b[j]=new S();
   b[i]=newSlot;for(int z=i+1;z<i+k;z++)b[z]=new S(newSlot);Check(Valid(a,b,i,newSlot,k));repeated++;
   b[i]=owned;Check(!Valid(a,b,i,newSlot,k));b[i]=newSlot;
   if(k>1){b[i+1]=new S();Check(!Valid(a,b,i,newSlot,k));}
  }
  int spell=count;TestPotion();Console.WriteLine("Real layout verifiers: "+spell+" spell assertions; "+repeated+" legal spell layouts; "+(count-spell)+" potion assertions; no game launched.");
  return 0;
 }
}
