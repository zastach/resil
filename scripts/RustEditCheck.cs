using Mono.Cecil;
using Mono.Cecil.Cil;
var game = ModuleDefinition.ReadModule("game.dll");
var mod = ModuleDefinition.ReadModule("original.dll");
foreach(var t in game.Types.Where(t=>t.Name=="BaseNetworkable"||t.Name=="BasePlayer"))
 foreach(var f in t.Fields.Where(f=>f.Name=="prefabID"||f.Name=="userID"||f.Name=="eyes"))
  Console.WriteLine($"GAME {f} {f.Attributes}");
Console.WriteLine($"SIGNED {mod.Assembly.Name.HasPublicKey}");
foreach(var m in mod.GetTypes().SelectMany(t=>t.Methods).Where(m=>m.HasBody))
 foreach(var i in m.Body.Instructions)
  if(i.Operand is MemberReference r && (r.Name.Contains("prefabID")||r.Name.Contains("eyes")||r.Name.Contains("userID")||r.FullName.Contains("EncryptedValue")))
   Console.WriteLine($"REF {m.DeclaringType.Name}.{m.Name} {i.OpCode} {r} NEXT {i.Next?.OpCode} {i.Next?.Operand as MemberReference}");
