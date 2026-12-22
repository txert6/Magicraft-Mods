using System;
namespace Magicraft.ChoiceShop.Direct {
 public static class SpellSaleRules {
  // The game creates the rows for each family up to its own generation maximum.
  // Both callers require a matching record in SpellConfig.dic. Never invent a level.
  public static bool Allows(int actualLevel){return actualLevel>0;}
 }
 // Creates at most one user-initiated open per focus/context; it never calls a restock action.
 public sealed class OrbPolicy {
  string offered,queued;bool focused;int lastFrame=-10,queuedFrame=-100;
  public OrbPolicy(string context){offered=context;}
  public bool Focused {get{return focused;}}
  public void Select(string context,bool hit,int frame){
   focused=hit&&!string.IsNullOrEmpty(offered)&&string.Equals(context,offered,StringComparison.Ordinal);
   if(focused)lastFrame=frame;else{queued=null;queuedFrame=-100;}
  }
  public bool Request(string context,bool near,int frame){
   if(!near||!focused||frame-lastFrame>4||frame<lastFrame||context!=offered)return false;
   if(queued!=null)return true;queued=context;queuedFrame=frame;return true;
  }
  public bool Consume(string context,bool near,int frame){
   var saved=queued;int from=queuedFrame;queued=null;queuedFrame=-100;
   return near&&focused&&saved!=null&&saved==context&&context==offered&&frame>=from&&frame-from<=2;
  }
  public void Clear(){offered=queued=null;focused=false;lastFrame=-10;queuedFrame=-100;}
 }
}
