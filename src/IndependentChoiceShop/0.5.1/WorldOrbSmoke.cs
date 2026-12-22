using System;
using Magicraft.ChoiceShop.Direct;
class WorldOrbSmoke{
 static int checks;
 static void Ok(bool yes,string label){checks++;if(!yes)throw new Exception(label);}
 static void Main(){
  var gate=new OrbPolicy("room-a/orb-1");
  Ok(!gate.Request("room-a/orb-1",true,40),"No proximity hit before key");
  gate.Select("room-a/orb-1",true,41);
  Ok(!gate.Request("room-a/orb-1",false,41),"Native focused orb but player beyond our reach");
  Ok(!gate.Request("room-b/orb-3",true,41),"Old room request");
  Ok(gate.Request("room-a/orb-1",true,41),"Near native interact with recognized target");
  Ok(gate.Request("room-a/orb-1",true,41),"Coalesces repeated native key events");
  Ok(gate.Consume("room-a/orb-1",true,42),"One open from current orb");
  Ok(!gate.Consume("room-a/orb-1",true,42),"Never two opens");
  gate.Select("room-a/orb-1",true,43);
  Ok(gate.Request("room-a/orb-1",true,43),"New request");
  gate.Select("room-a/orb-1",false,43);
  Ok(!gate.Consume("room-a/orb-1",true,44),"Original refresh ball became nearest; cancel only our open");
  gate.Select("room-a/orb-1",true,45);
  Ok(!gate.Request("room-a/orb-1",true,50),"Older native focus denied");
  gate.Select("room-a/orb-1",true,51);
  Ok(gate.Request("room-a/orb-1",true,51)&&!gate.Consume("room-a/orb-1",false,52),"Walked away before request processed");
  gate.Select("room-a/orb-1",true,55);
  Ok(gate.Request("room-a/orb-1",true,55)&&!gate.Consume("room-a/orb-2",true,56),"Original refreshed while request pending");
  gate.Select("room-a/orb-1",true,57);
  Ok(gate.Request("room-a/orb-1",true,57)&&!gate.Consume("room-a/orb-1",true,61),"Old queued input drained not launched");
  gate.Select("room-a/orb-1",true,67);
  Ok(gate.Request("room-a/orb-1",true,67),"Intent queued");
  gate.Clear();Ok(!gate.Consume("room-a/orb-1",true,68),"Destroyed orb cancels intent");
  for(int level=1;level<=25;level++)Ok(SpellSaleRules.Allows(level),"Configured tier "+level);
  Ok(SpellSaleRules.Allows(9999),"No shop-specific upper bound");
  Ok(!SpellSaleRules.Allows(0)&&!SpellSaleRules.Allows(-1),"Invalid ranks not sold");
  Console.WriteLine("World entry and spell mode rules: "+checks+" offline assertions.");
 }
}
