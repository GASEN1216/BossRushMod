using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BossRush
{
    internal partial class CourierProbe
    {
        private class Transform { public T GetComponent<T>() where T:class { return null; } }
        private class CourierNPCController {public void StopTalking(){} public void StartTalking(){}}
        private class CourierMovement {public void SetInService(bool active){}}
        private static Transform courierNPCTransform;
        private static CourierNPCController courierController;
        private static CourierMovement courierMovement;
        private static class CourierService {public static bool IsServiceActive;}
        private static bool isServiceActive;
        private static int depositSessionGeneration;
        private class Root {public int StackCount=1;}
        private class Tree { public int RootTypeID=77;public Root RootData=new Root(); }
        private class Deposit { public Tree itemData=new Tree();public int itemValue=25;public int GetCurrentFee(){return 2;} }
        private static class DepositDataManager
        {
            internal static List<Deposit> Rows=new List<Deposit>();
            public static bool CanWrite=true;
            public static void Load(){}
            public static List<Deposit> GetAllItems(){return Rows;}
        }
        private static class StockShopDatabase
        {
            public class ItemEntry {public bool forceUnlock,lockInDemo;public int typeID,maxStock;public float priceFactor,possibility;}
        }
        private class StockShop
        {
            public class Entry
            {
                public StockShopDatabase.ItemEntry Data;
                public int CurrentStock;
                public bool Show;
                public Entry(StockShopDatabase.ItemEntry entry){Data=entry;}
            }
            public List<Entry> entries=new List<Entry>();
            public void ShowUI(){}
        }
        private class Item {public int GetTotalRawValue(){return 25;}}
        private static Dictionary<int,Item> depositItemInstances=new Dictionary<int,Item>();
        private static Dictionary<StockShop.Entry,int> entryIndexMapping=new Dictionary<StockShop.Entry,int>();
        private static StockShop depositShop=new StockShop();
        private static Task CreateDepositShopAsync(){RefreshShopEntries();return Task.CompletedTask;}
        private static class UniTask {public static Task DelayFrame(int frames){return Task.CompletedTask;}}
        private static class NotificationText {public static void Push(string text){}}
        private static class L10n {public static string T(string cn,string en){return en;}}
        private static void InitializeReflection(){}
        private static void BindPlayerInventory(){}
        private static void RegisterEvents(){}
        private static void UnregisterEvents(){}
        private static void RegisterShopSelectionEvent(){}
        private static void UpdateAllItemDisplays(){}
        private static void Cleanup(){}
        private static void ModifyShopUITextOnce(){}
        private static void CreateQuickDepositButton(){}
        private static void PlayQuackSound(){}
        private static bool IsZombieModeTemporaryCourierPurificationService(){return false;}
        private static class EconomyManager
        {
            internal static List<int> Unlocked=new List<int>();
            public static bool IsUnlocked(int id){return Unlocked.Contains(id);}
            public static void Unlock(int id,bool confirm,bool show){Unlocked.Add(id);}
        }
        internal static void Probe()
        {
            EconomyManager.Unlocked.Add(66);
            DepositDataManager.Rows.Add(new Deposit());
            OpenServiceAsync(null).GetAwaiter().GetResult();
            var entry=depositShop.entries.Single();
            bool available=entry.Show && entry.Data.forceUnlock && entry.CurrentStock==1;
            DepositDataManager.Rows.RemoveAt(entryIndexMapping[entry]);
            RefreshShopEntries();
            var snapshot=EconomyManager.Unlocked.ToArray();
            EconomyManager.Unlocked=new List<int>(snapshot);
            Program.Check(available && depositShop.entries.Count==0 && EconomyManager.IsUnlocked(66) &&
                !EconomyManager.IsUnlocked(77),"courier local="+available+" official after reload="+EconomyManager.IsUnlocked(77));
        }
    }
}
