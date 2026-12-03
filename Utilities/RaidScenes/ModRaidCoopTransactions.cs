using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>玩家侧实物预留。共享机关只在收到已付款事实之后生效。</summary>
    internal sealed class ModRaidCoopTransactions : IDisposable
    {
        private sealed class Transaction
        {
            internal string Room, Asset;
            internal Action Commit, Rollback;
            internal bool? Accepted;
        }

        private readonly Dictionary<string, Transaction> transactions = new Dictionary<string, Transaction>(StringComparer.Ordinal);

        internal bool Reserve(string id, Action commit, Action rollback)
        {
            string room = BossRushCoop.RunId, asset = BossRushCoop.LocalAssetId;
            if (!BossRushCoop.IsClient || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(room) || string.IsNullOrEmpty(asset)
                || commit == null || rollback == null || transactions.ContainsKey(id)) return false;
            transactions.Add(id, new Transaction { Room = room, Asset = asset, Commit = commit, Rollback = rollback });
            return true;
        }

        internal bool Complete(string id, bool accepted)
        {
            Transaction transaction;
            if (!BossRushCoop.IsClient || string.IsNullOrEmpty(id) || !transactions.TryGetValue(id, out transaction)
                || transaction.Room != BossRushCoop.RunId || transaction.Asset != BossRushCoop.LocalAssetId) return false;
            if (transaction.Accepted.HasValue) return transaction.Accepted.Value == accepted;
            transaction.Accepted = accepted;
            if (accepted) transaction.Commit(); else transaction.Rollback();
            transaction.Commit = transaction.Rollback = null;
            return true;
        }

        internal void CancelUnsent(string id)
        {
            Transaction transaction;
            if (string.IsNullOrEmpty(id) || !transactions.TryGetValue(id, out transaction)) return;
            transactions.Remove(id);
            if (!transaction.Accepted.HasValue) transaction.Rollback();
        }

        internal bool IsCommitted(string id)
        {
            Transaction transaction;
            return !string.IsNullOrEmpty(id) && transactions.TryGetValue(id, out transaction) && transaction.Accepted == true;
        }

        internal void ForgetCompleted(string id)
        {
            Transaction transaction;
            if (!string.IsNullOrEmpty(id) && transactions.TryGetValue(id, out transaction) && transaction.Accepted.HasValue)
                transactions.Remove(id);
        }

        public void Dispose()
        {
            foreach (Transaction transaction in transactions.Values)
                if (!transaction.Accepted.HasValue) transaction.Rollback();
            transactions.Clear();
        }
    }
}
