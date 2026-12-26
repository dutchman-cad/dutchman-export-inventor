using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>Inventor listed no bends for an unfold or refold.</summary>
    public sealed class EmptyBendListException : InvalidOperationException
    {
        public EmptyBendListException(string operation) : base(operation + ": the bend list is empty") { }
    }

    /// <summary>SolidCraft 0.61 fold commands have no bend selection parameter.</summary>
    public static class SheetFoldCompatibility
    {
        // Snapshot before rolling history back: feature selection is state-dependent.
        // Use Count/Item, not the COM enumerator (which can be empty in 2016).
        public static List<T> ReadSelection<T>(Func<int> count, Func<int, T> item,
            bool refold) where T : class
        {
            string operation = refold ? "RefoldFeature" : "UnfoldFeature";
            try
            {
                int length = count();
                if (length <= 0) throw new EmptyBendListException(operation);
                List<T> bends = new List<T>();
                for (int i = 1; i <= length; i++)
                {
                    T bend = item(i);
                    if (bend == null || bends.Contains(bend))
                        throw new InvalidOperationException("Bends contains a null or duplicate item");
                    bends.Add(bend);
                }
                if (count() != length) throw new InvalidOperationException("Bends changed during read");
                return bends;
            }
            catch (EmptyBendListException) { throw; }
            catch (Exception ex)
            {
                throw new InvalidOperationException(operation + " Bends selection not supported yet: " + ex.Message, ex);
            }
        }

        // Read and map while the selection is alive; ids are positions in the
        // component's existing bend collection, never selection-local numbers.
        // refusedWhileRolled runs before history is restored, so a refusal can still
        // record what is there without moving the end of part again.
        public static List<int> ReadUnfold<T>(Func<int> count, Func<int, T> item,
            Func<IEnumerable<T>> partBends, bool laterRefold, Action roll, Action restore,
            Action refusedWhileRolled = null) where T : class
        {
            bool rolled = count() == 0 && laterRefold, reading = false;
            try
            {
                if (rolled)
                {
                    try { roll(); }
                    catch { throw new EmptyBendListException("UnfoldFeature"); }
                }
                reading = true;
                List<T> selected = ReadSelection<T>(count, item, false);
                List<T> canonical = new List<T>(partBends());
                List<int> ids = new List<int>();
                foreach (T bend in selected)
                {
                    int index = bend == null ? -1 : canonical.IndexOf(bend);
                    if (index < 0 || ids.Contains(index + 1))
                        throw new InvalidOperationException("UnfoldFeature Bends selection contains an unknown, null, or duplicate bend");
                    ids.Add(index + 1);
                }
                return ids;
            }
            catch (Exception)
            {
                if (rolled && reading && refusedWhileRolled != null) refusedWhileRolled();
                throw;
            }
            finally { if (rolled) restore(); }
        }

        public static void RequireAllBends(int bodyBends, int selectedBends,
            bool everyBodyBendSelected, bool refold)
        {
            string operation = refold ? "refold" : "unfold";
            if (bodyBends <= 0 || selectedBends <= 0)
                throw new InvalidOperationException(operation + " not supported yet: bend selection is empty or its body has no identifiable bends");
            if (!everyBodyBendSelected || bodyBends != selectedBends)
                throw new InvalidOperationException(operation + " not supported yet: unfold/refold of selected bends: SolidCraft 0.61 sheet."
                    + operation + " takes no bend selection and operates on every bend only");
        }
    }
}
