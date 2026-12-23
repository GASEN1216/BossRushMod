using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

// Reads installed DLL metadata/IL only. No Unity assembly is loaded or executed by this check.
internal static class OfficialAssemblyContract
{
    private static readonly Dictionary<ushort, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Static|BindingFlags.Public)
        .Where(f=>f.FieldType==typeof(OpCode)).Select(f=>(OpCode)f.GetValue(null)).ToDictionary(c=>unchecked((ushort)c.Value));
    private static string Name(MetadataReader r, EntityHandle h)
    {
        if(h.Kind==HandleKind.MethodSpecification)return Name(r,r.GetMethodSpecification((MethodSpecificationHandle)h).Method);
        if(h.Kind==HandleKind.MemberReference){var m=r.GetMemberReference((MemberReferenceHandle)h);return Name(r,m.Parent)+"."+r.GetString(m.Name);}
        if(h.Kind==HandleKind.MethodDefinition){var m=r.GetMethodDefinition((MethodDefinitionHandle)h);return Name(r,m.GetDeclaringType())+"."+r.GetString(m.Name);}
        if(h.Kind==HandleKind.FieldDefinition)return r.GetString(r.GetFieldDefinition((FieldDefinitionHandle)h).Name);
        if(h.Kind==HandleKind.TypeReference)return r.GetString(r.GetTypeReference((TypeReferenceHandle)h).Name);
        if(h.Kind==HandleKind.TypeDefinition)return r.GetString(r.GetTypeDefinition((TypeDefinitionHandle)h).Name);
        return h.Kind.ToString();
    }
    private static TypeDefinition Type(MetadataReader r,string name) {return r.GetTypeDefinition(r.TypeDefinitions.Single(h=>r.GetString(r.GetTypeDefinition(h).Name)==name));}
    private sealed class Instruction
    {
        internal int Offset, BranchTarget;
        internal OpCode Op;
        internal string Reference;
    }
    private static int ParameterCount(MetadataReader r, MethodDefinition method)
    {
        var blob=r.GetBlobReader(method.Signature);
        var header=blob.ReadSignatureHeader();
        if(header.IsGeneric)blob.ReadCompressedInteger();
        return blob.ReadCompressedInteger();
    }
    private static List<Instruction> Instructions(PEReader pe, MetadataReader r,string type,string method,int parameters=-1)
    {
        var m=r.GetMethodDefinition(Type(r,type).GetMethods().Single(h=>r.GetString(r.GetMethodDefinition(h).Name)==method
            && (parameters<0 || ParameterCount(r,r.GetMethodDefinition(h))==parameters)));
        return Instructions(pe,r,m);
    }
    private static List<Instruction> Instructions(PEReader pe, MetadataReader r, MethodDefinition m)
    {
        byte[] il=pe.GetMethodBody(m.RelativeVirtualAddress).GetILBytes();var result=new List<Instruction>();
        for(int i=0;i<il.Length;)
        {
            var instruction=new Instruction { Offset=i, BranchTarget=-1 };
            ushort code=il[i++];if(code==0xfe)code=(ushort)(0xfe00|il[i++]);OpCode op=Codes[code];int size;
            switch(op.OperandType){case OperandType.InlineNone:size=0;break;case OperandType.ShortInlineBrTarget:case OperandType.ShortInlineI:case OperandType.ShortInlineVar:size=1;break;case OperandType.InlineVar:size=2;break;case OperandType.InlineI8:case OperandType.InlineR:size=8;break;case OperandType.InlineSwitch:size=4+BitConverter.ToInt32(il,i)*4;break;default:size=4;break;}
            instruction.Op=op;
            if(op.OperandType==OperandType.InlineMethod||op.OperandType==OperandType.InlineField)instruction.Reference=Name(r,MetadataTokens.EntityHandle(BitConverter.ToInt32(il,i)));
            if(op.OperandType==OperandType.ShortInlineBrTarget)instruction.BranchTarget=i+size+unchecked((sbyte)il[i]);
            if(op.OperandType==OperandType.InlineBrTarget)instruction.BranchTarget=i+size+BitConverter.ToInt32(il,i);
            result.Add(instruction);
            i+=size;
        }
        return result;
    }
    private static List<string> References(PEReader pe, MetadataReader r,string type,string method,int parameters=-1)
    {
        var refs=Instructions(pe,r,type,method,parameters).Where(i=>i.Reference!=null).Select(i=>i.Reference).ToList();
        Console.WriteLine(type+"."+method+": "+string.Join(" -> ",refs));return refs;
    }
    private static void Require(bool ok,string label){if(!ok)throw new Exception("DLL contract: "+label);}
    private static void Ordered(List<string> refs,params string[] names)
    {
        int from=0;foreach(string name in names){int at=refs.FindIndex(from,s=>s==name);Require(at>=0,"ordered "+name);from=at+1;}
    }
    internal static void Run(string managed)
    {
        using(var stream=File.OpenRead(Path.Combine(managed,"TeamSoda.Duckov.Core.dll")))using(var pe=new PEReader(stream))
        {
            var r=pe.GetMetadataReader();Console.WriteLine("Official Core MVID="+r.GetGuid(r.GetModuleDefinition().Mvid));
            // 存档测试替身必须遵循现装 DLL：槽位选择先读磁盘缓存再发事件，SaveFile 只写缓存、不自动采集。
            Ordered(References(pe,r,"SavesSystem","set_CurrentSlot"),"PlayerPrefs.SetInt","SavesSystem.CacheFile");
            Ordered(References(pe,r,"SavesSystem","SetFile"),"cached","SavesSystem.set_CurrentSlot","Action.Invoke");
            Ordered(References(pe,r,"SavesSystem","KeyExisits",1),"SavesSystem.CacheFile","SavesSystem.get_CurrentFilePath","ES3.KeyExists");
            Ordered(References(pe,r,"SavesSystem","Load",1),"SavesSystem.CacheFile","ES3.KeyExists","ES3.Load");
            Ordered(References(pe,r,"SavesSystem","Save",2),"SavesSystem.CacheFile","ES3.Save");
            var physicalSave=References(pe,r,"SavesSystem","SaveFile");
            Ordered(physicalSave,"SavesSystem.SetAsOldGame","ES3.StoreCachedFile");
            Require(!physicalSave.Contains("SavesSystem.CollectSaveData"),"SaveFile does not collect pending Mod state automatically");
            var saveMethod=r.GetMethodDefinition(Type(r,"SavesSystem").GetMethods().Single(h=>r.GetString(r.GetMethodDefinition(h).Name)=="SaveFile"));
            var saveBody=pe.GetMethodBody(saveMethod.RelativeVirtualAddress);
            Require(saveBody.ExceptionRegions.Length==0,"official SaveFile has no exception handler to release saving after an IO failure");
            var savingField=Type(r,"SavesSystem").GetFields().Select(h=>r.GetFieldDefinition(h)).Single(f=>r.GetString(f.Name)=="saving");
            Require((savingField.Attributes & FieldAttributes.Static)!=0 && (savingField.Attributes & FieldAttributes.FieldAccessMask)==FieldAttributes.Private,
                "owned save wrapper reflects the current official private static saving field");
            var saveInstructions=Instructions(pe,r,"SavesSystem","SaveFile");
            int storeAt=saveInstructions.FindIndex(i=>i.Reference=="ES3.StoreCachedFile");
            var latchWrites=saveInstructions.Select((instruction,index)=>new { instruction,index }).Where(x=>x.instruction.Op==OpCodes.Stsfld && x.instruction.Reference=="saving").ToArray();
            Require(latchWrites.Length==2 && latchWrites[0].index<storeAt && latchWrites[1].index>storeAt
                && saveInstructions[latchWrites[0].index-1].Op==OpCodes.Ldc_I4_1
                && saveInstructions[latchWrites[1].index-1].Op==OpCodes.Ldc_I4_0,
                "official save owns false to true to StoreCachedFile to false latch sequence");
            var harvest=References(pe,r,"Crop","Harvest");Ordered(harvest,"Cost.Return","UniTaskExtensions.Forget","Crop.DestroyCrop");Require(harvest.Count(s=>s=="Cost.Return")==1,"one harvest delivery");
            string returnState=r.GetString(r.GetTypeDefinition(Type(r,"Cost").GetNestedTypes().Single(h=>r.GetString(r.GetTypeDefinition(h).Name).StartsWith("<Return>d__",StringComparison.Ordinal))).Name);
            var delivery=References(pe,r,returnState,"MoveNext");
            Ordered(delivery,"ItemAssetsCollection.InstantiateAsync","Item.get_MaxStackCount","toPlayerInventory",
                "ItemUtilities.SendToPlayerCharacterInventory","ItemUtilities.SendToPlayerStorage");
            // Inventory API returns success; Cost.Return owns the fallback, not the inventory API.
            var route=Instructions(pe,r,returnState,"MoveNext");
            int send=route.FindIndex(i=>i.Reference=="ItemUtilities.SendToPlayerCharacterInventory");
            int storage=route.FindIndex(i=>i.Reference=="ItemUtilities.SendToPlayerStorage");
            var branch=route[send+1];
            Require((branch.Op==OpCodes.Brtrue||branch.Op==OpCodes.Brtrue_S)
                && branch.BranchTarget>route[storage].Offset,"successful backpack delivery skips storage");
            Require(route.Skip(send+2).Take(storage-send-2).All(i=>i.Op.FlowControl!=FlowControl.Branch
                && i.Op.FlowControl!=FlowControl.Cond_Branch),"failed backpack delivery falls through to storage");
            Console.WriteLine("Cost.Return inventory failure falls through to storage; success branches to IL_"+branch.BranchTarget.ToString("x4"));
            Require(References(pe,r,"ItemUtilities","SendToPlayerCharacterInventory").Contains("ItemUtilities.AddAndMerge"),"inventory route uses official merge");
            Ordered(References(pe,r,"ItemUtilities","SendToPlayerStorage"),"Item.Detach","PlayerStorage.Push");
            Ordered(References(pe,r,"PlayerStorage","Push"),"Item.Combine","Inventory.GetFirstEmptyPosition",
                "Inventory.AddAt","PlayerStorage.get_IncomingItemBuffer","ItemTreeData.FromItem","ItemTreeExtensions.DestroyTree");
            var use=References(pe,r,"CA_UseItem","OnFinish");Ordered(use,"Item.Use","Item.get_StackCount","Item.set_StackCount");
            Require(Type(r,"CA_UseItem").GetFields().Any(h=>r.GetString(r.GetFieldDefinition(h).Name)=="item"),"fruit prefix injected item field exists");
            Require(Type(r,"CharacterActionBase").GetFields().Any(h=>r.GetString(r.GetFieldDefinition(h).Name)=="characterController"),"fruit prefix character owner exists");
            References(pe,r,"CA_Attack","OnStart");References(pe,r,"CharacterMainControl","Attack");
            // Fruit morph: SetCharacterModel resets holdWeaponBeforeUse; CA_UseItem.OnStop switches back from it.
            Ordered(References(pe,r,"CharacterMainControl","SetCharacterModel"),"CharacterMainControl.StoreHoldWeaponBeforeUse",
                "CharacterMainControl.ChangeHoldItem","CharacterMainControl.SwitchToWeaponBeforeUse");
            Require(Type(r,"CharacterMainControl").GetFields().Any(h=>r.GetString(r.GetFieldDefinition(h).Name)=="holdWeaponBeforeUse"),"morph restores official holdWeaponBeforeUse");
            Require(References(pe,r,"CA_UseItem","OnStop").Contains("CharacterMainControl.SwitchToWeaponBeforeUse"),"use action returns the pre-use weapon on stop");
            Require(References(pe,r,"CharacterMainControl","ChangeHoldItem").Contains("CharacterMainControl.CanEditInventory"),"hold changes are gated by running actions");
            Require(References(pe,r,"Health","ElementFactor").Contains("TimeOfDayController.get_CurrentWeather"),"rain fire penalty source still in ElementFactor");
            // Garden recovery: Load re-reads the save; missing CropInfo still leaves the crop registered.
            Ordered(References(pe,r,"Garden","Load"),"Crop.Initialize");
            Require(References(pe,r,"Crop","Initialize").Contains("CropDatabase.GetCropInfo"),"crop load depends on injected CropInfo");
            Ordered(References(pe,r,"Quest","TryComplete"),"Quest.get_Complete","Quest.AreTasksFinished","Quest.set_Complete");
            Require(References(pe,r,"QuestGiver","Start").Contains("InteractableBase.Start"),
                "late givers reach the existing InteractableBase.Start postfix");
            // 每次读取都按任务目标排序，返回的原表也被官方接取和交付事件原地增删。
            Ordered(References(pe,r,"QuestManager","get_ActiveQuests"),"activeQuests","TypeSpecification.Sort","activeQuests");
            var compare=Type(r,"QuestManager").GetNestedTypes().SelectMany(h=>r.GetTypeDefinition(h).GetMethods())
                .Select(h=>r.GetMethodDefinition(h)).Single(m=>r.GetString(m.Name).StartsWith("<get_ActiveQuests>b__",StringComparison.Ordinal));
            Require(Instructions(pe,r,compare).Count(i=>i.Reference=="Quest.AreTasksFinished")==2,
                "active quest comparison checks both quests");
            Require(References(pe,r,"Quest","AreTasksFinished").Contains("Task.IsFinished"),"sorting samples task completion");
            Require(References(pe,r,"Task","IsFinished").Contains("Task.CheckFinished"),"sorting reaches the goal predicate");
            Ordered(References(pe,r,"QuestManager","ActivateQuest"),"activeQuests","TypeSpecification.Add");
            Ordered(References(pe,r,"QuestManager","OnQuestCompleted"),"activeQuests","TypeSpecification.Remove","historyQuests","TypeSpecification.Add");
            References(pe,r,"QuestManager","GenerateSaveData");
            foreach(string type in new[]{"Quest","Task","Reward"})
            {
                var fields=Type(r,type).GetFields().Select(h=>r.GetString(r.GetFieldDefinition(h).Name)).ToArray();
                foreach(string name in type=="Quest"?new[]{"id","questGiverID","requiredItemID","requiredItemCount","rewards"}:new[]{"id","master"})Require(fields.Contains(name),type+"."+name);
            }
        }
        using(var stream=File.OpenRead(Path.Combine(managed,"ItemStatsSystem.dll")))using(var pe=new PEReader(stream))
        {
            var r=pe.GetMetadataReader();Ordered(References(pe,r,"UsageUtilities","Use"),"UsageBehavior.CanBeUsed","UsageBehavior.Use");
        }
        using(var stream=File.OpenRead(Path.Combine(managed,"EasySave3.dll")))using(var pe=new PEReader(stream))
        {
            var r=pe.GetMetadataReader();
            Require(References(pe,r,"ES3File","CacheFile").Contains("ES3.LoadRawBytes"),"official cache reload reads physical file bytes");
            Require(References(pe,r,"ES3File","Store").Contains("ES3File.Sync"),"official physical write synchronizes the cached file");
        }
        Console.WriteLine("Official quest/garden/use DLL contracts: PASS");
    }
}
