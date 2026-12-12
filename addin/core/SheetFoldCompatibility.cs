using System;

namespace Dutchman.Export
{
    /// <summary>SolidCraft 0.61 fold commands have no bend selection parameter.</summary>
    public static class SheetFoldCompatibility
    {
        public static void RequireAllBends(int bodyBends, int selectedBends,
            bool everyBodyBendSelected, bool refold)
        {
            string operation = refold ? "refold" : "unfold";
            if (bodyBends <= 0 || selectedBends <= 0)
                throw new InvalidOperationException(operation + " bend selection is empty or its body has no identifiable bends");
            if (!everyBodyBendSelected || bodyBends != selectedBends)
                throw new InvalidOperationException(operation + " of selected bends: SolidCraft 0.61 sheet."
                    + operation + " takes no bend selection and operates on every bend only");
        }
    }
}
