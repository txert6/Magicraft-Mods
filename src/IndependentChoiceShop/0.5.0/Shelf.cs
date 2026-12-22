using System;
using System.Collections.Generic;
using Magicraft.ChoiceShop.Direct;
namespace Magicraft.ChoiceShop.UnityUI {
 public sealed class Goods {
  public readonly GoodsKind Kind;
  public readonly int Id,Tier,Family;
  public readonly string Name,Group;
  internal readonly List<Tag> Tags=new List<Tag>();
  internal string Summary="";
  public int Owned, WandSlot=-1;
  internal object SaleInstance;
  public Goods(GoodsKind kind,int id,int tier,string name,string group,int family=0){
   Kind=kind;Id=id;Tier=tier;Name=name??"";Group=group??"";
   Family=kind==GoodsKind.Spell&&family>0?family:id;
  }
  internal Goods Tagged(string axis,string label,float order=0){
   if(!string.IsNullOrEmpty(label))Tags.Add(new Tag(axis,label,order));return this;
  }
 }
 internal sealed class Tag {
  internal readonly string Axis,Label;
  internal readonly float Order;
  internal Tag(string axis,string label,float order){Axis=axis;Label=label;Order=order;}
 }
 internal sealed class Family {
  internal readonly List<Goods> Ranks=new List<Goods>();
  internal Goods First {get{return Ranks[0];}}
  internal void Sort(){
   Ranks.Sort((a,b)=>a.Tier==b.Tier?a.Id.CompareTo(b.Id):a.Tier.CompareTo(b.Tier));
  }
 }
 // Filtering is opt-in. Keep the original flat order and expand only one selected family.
 internal sealed class Shelf {
  internal const string Store="商店刷新",Boss="首领掉落";
  internal static readonly string[] Chapters={"第一大关","第二大关","第三大关","第四大关","第五大关"};
  // Normal store stages 1/2, 3/4, ... and the boss reward at the end of each pair.
  internal static int Chapter(int stage,bool boss){
   if(!boss&&stage==1)return 1;
   if(stage<2||stage%2!=0||stage>(boss?10:8))return 0;
   return stage/2+(boss?0:1);
  }
  internal static string Pool(int stage,bool boss){
   int i=Chapter(stage,boss);return i==0?null:Chapters[i-1];
  }
  internal readonly List<Family> All=new List<Family>();
  internal readonly List<Family> Visible=new List<Family>();
  internal readonly List<string> Axes=new List<string>();
  internal readonly Dictionary<string,List<Tag>> Options=new Dictionary<string,List<Tag>>();
  internal readonly Dictionary<string,Tag> Chosen=new Dictionary<string,Tag>();
  internal void Load(IList<Goods> items){
   All.Clear();Visible.Clear();Options.Clear();Axes.Clear();Chosen.Clear();
   if(items==null)return;
   var grouped=new Dictionary<int,Family>();
   foreach(var x in items){
    Family f;
    int key=x.WandSlot>=0?-(x.WandSlot+1):x.Family;
    if(!grouped.TryGetValue(key,out f)){f=new Family();All.Add(f);grouped.Add(key,f);}
    f.Ranks.Add(x);
    foreach(var tag in x.Tags){
     List<Tag> opts;
     if(!Options.TryGetValue(tag.Axis,out opts)){opts=new List<Tag>();Options.Add(tag.Axis,opts);Axes.Add(tag.Axis);}
     if(!opts.Exists(t=>t.Label==tag.Label))opts.Add(tag);
    }
   }
   foreach(var group in All)group.Sort();
   foreach(var list in Options.Values)list.Sort((a,b)=>a.Order==b.Order?string.CompareOrdinal(a.Label,b.Label):a.Order.CompareTo(b.Order));
   Axes.Sort((a,b)=>Weight(a).CompareTo(Weight(b)));
   Apply("");
  }
  static int Weight(string a){
   switch(a){case Store:case "用途":return 1;case Boss:case "品质":return 2;case "普通格":return 3;
    case "后置格":return 4;case "基础散射":return 5;case "同时释放":return 6;default:return 7;}
  }
  internal bool Active(Tag t){Tag on;return Chosen.TryGetValue(t.Axis,out on)&&on.Label==t.Label;}
  internal void Toggle(Tag t){
   if(Active(t)){Chosen.Remove(t.Axis);return;}
   if(t.Axis==Store)Chosen.Remove(Boss);
   if(t.Axis==Boss)Chosen.Remove(Store);
   Chosen[t.Axis]=t;
  }
  static bool Has(Goods g,Tag wanted){
   foreach(var t in g.Tags)if(t.Axis==wanted.Axis&&t.Label==wanted.Label)return true;
   return false;
  }
  bool Accept(Goods g,Tag suggestion=null){
   if(suggestion!=null&&!Has(g,suggestion))return false;
   foreach(var pair in Chosen){
    if(suggestion!=null&&(suggestion.Axis==pair.Key||
       (suggestion.Axis==Store&&pair.Key==Boss)||(suggestion.Axis==Boss&&pair.Key==Store)))continue;
    if(!Has(g,pair.Value))return false;
   }
   return true;
  }
  internal bool Available(Tag option,string query){
   if(Active(option))return true;
   foreach(var f in All)foreach(var g in f.Ranks)
    if(Accept(g,option)&&ShopPresentation.Matches(g.Name,g.Group,query))return true;
   return false;
  }
  internal void Apply(string query){
   Visible.Clear();
   foreach(var f in All){
    foreach(var g in f.Ranks)if(Accept(g)&&ShopPresentation.Matches(g.Name,g.Group,query)){Visible.Add(f);break;}
   }
  }
  internal string Caption(){
   var s=new List<string>();
   foreach(var a in Axes)if(Chosen.ContainsKey(a)){
    string v=Chosen[a].Label;
    s.Add((a==Store||a==Boss||a=="普通格"||a=="后置格"?a+" ":"")+v);
   }
   return string.Join("  ·  ",s.ToArray());
  }
 }
 internal static class OrderMath {
  internal const int Limit=99;
  internal static int Max(long wallet,long cost){return wallet<0||cost<=0?0:(int)Math.Min(Limit,wallet/cost);}
  internal static bool Valid(long wallet,long cost,int count){return count>=1&&count<=Max(wallet,cost);}
 }
}
