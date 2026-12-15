using Mono.Cecil;
using Mono.Cecil.Cil;
var game = ModuleDefinition.ReadModule("game.dll");
var mod = ModuleDefinition.ReadModule("original.dll");
if(mod.Assembly.Name.HasPublicKey) throw new Exception("Unexpected signed assembly");
IEnumerable<Instruction> Code(ModuleDefinition a) => a.GetTypes().SelectMany(t=>t.Methods).Where(m=>m.HasBody).SelectMany(m=>m.Body.Instructions);
var changes = new Dictionary<string,int>();
foreach(var i in Code(mod)){
 if(i.Operand is not MemberReference r) continue;
 string? field = r.FullName switch {
 "System.UInt32 BaseNetworkable::get_prefabID()" => "prefabID",
 "PlayerEyes BasePlayer::get_eyes()" => "eyes",
 "EncryptedValue`1<System.UInt64> BasePlayer::userID" => "userID",
 _ => null };
 if(field==null) continue;
 var target=game.GetType(r.DeclaringType.FullName).Fields.Single(f=>f.Name==field && f.IsPublic && !f.IsStatic);
 if(field=="userID"){
   var next=i.Next;
   if(target.FieldType.FullName!="System.UInt64" || i.OpCode!=OpCodes.Ldfld || next.OpCode!=OpCodes.Call || next.Operand is not MethodReference op || op.Name!="op_Implicit" || op.DeclaringType.FullName!="EncryptedValue`1<System.UInt64>") throw new Exception("Unexpected userID conversion");
   next.OpCode=OpCodes.Nop; next.Operand=null;
 }else if(i.OpCode!=OpCodes.Callvirt || target.FieldType.FullName!=((MethodReference)r).ReturnType.FullName) throw new Exception("Unexpected getter");
 i.OpCode=OpCodes.Ldfld;
 i.Operand=new FieldReference(field,field=="userID"?mod.TypeSystem.UInt64:((MethodReference)r).ReturnType,r.DeclaringType);
 changes[field]=changes.GetValueOrDefault(field)+1;
}
if(changes["prefabID"]!=16 || changes["eyes"]!=4 || changes["userID"]!=2) throw new Exception("Unexpected change count");
mod.Write("patched.dll");
using var check=ModuleDefinition.ReadModule("patched.dll");
var code=Code(check).ToArray();
if(code.Length!=Code(mod).Count() || check.Assembly.Name.FullName!=mod.Assembly.Name.FullName) throw new Exception("Invalid output");
foreach(var i in code)
 if(i.Operand is MemberReference r && (r.Name=="get_prefabID"||r.Name=="get_eyes"||r.FullName.Contains("EncryptedValue"))) throw new Exception("Stale reference");
foreach(var pair in changes){
 var f=game.GetType(pair.Key=="prefabID"?"BaseNetworkable":"BasePlayer").Fields.Single(f=>f.Name==pair.Key);
 if(code.Count(i=>i.OpCode==OpCodes.Ldfld && i.Operand is FieldReference fr && fr.FullName==f.FullName)!=pair.Value) throw new Exception("Invalid field count");
 Console.WriteLine($"VERIFIED {pair.Value} reads of {f}");
}
