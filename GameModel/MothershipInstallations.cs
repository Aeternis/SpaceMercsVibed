using System;
using System.Collections.Generic;

namespace SpaceMercsVibed
{
    public enum MothershipCondition
    {
        WorkingOrder,
        Broken,
        NotInstalled,
        WorkInProgress
    }

    // One installation on the mothership tree. The catalog is the YAML seed.
    // The company keeps its own copy, so later events can change a live item.
    public class MothershipInstallation
    {
        public const string WorkingOrderLabel = "Working Order";
        public const string BrokenLabel = "Broken";
        public const string NotInstalledLabel = "Not Installed";
        public const string WorkInProgressLabel = "Work In Progress";

        public string Name = "";
        public string Description = "";
        public string State = "";
        public int InstallCost;
        public int RepairCost;
        public int InstallCredits;
        public int RepairCredits;
        public int ChargedCredits;
        public List<string> BrokenEffects = new();
        public List<string> FixedEffects = new();
        public List<string> InstallEffects = new();
        public List<MothershipInstallation> Children = new();

        public MothershipCondition Condition = MothershipCondition.WorkingOrder;
        public int PointsRemaining;
        // True while a work order is installing an item that was not installed.
        public bool Installing;

        static readonly List<MothershipInstallation> Catalog = new();

        // Broken and work in progress count as broken for effect checks.
        public bool ActsBroken =>
            Condition == MothershipCondition.Broken
            || Condition == MothershipCondition.WorkInProgress;

        public string Label => LabelOf(Condition);

        public static string LabelOf(MothershipCondition condition)
        {
            if (condition == MothershipCondition.Broken)
                return BrokenLabel;
            if (condition == MothershipCondition.NotInstalled)
                return NotInstalledLabel;
            if (condition == MothershipCondition.WorkInProgress)
                return WorkInProgressLabel;
            return WorkingOrderLabel;
        }

        public static bool TryParseState(string text, out MothershipCondition condition)
        {
            if (text == WorkingOrderLabel)
                condition = MothershipCondition.WorkingOrder;
            else if (text == BrokenLabel)
                condition = MothershipCondition.Broken;
            else if (text == NotInstalledLabel)
                condition = MothershipCondition.NotInstalled;
            else if (text == WorkInProgressLabel)
                condition = MothershipCondition.WorkInProgress;
            else
            {
                condition = MothershipCondition.WorkingOrder;
                return false;
            }
            return true;
        }

        public bool HasDirectBrokenChild()
        {
            if (Children == null)
                return false;
            for (int i = 0; i < Children.Count; i++)
            {
                MothershipInstallation child = Children[i];
                if (child != null && child.ActsBroken)
                    return true;
            }
            return false;
        }

        // Points still owed. A job that has not started uses the install or repair cost.
        public int QuotePoints()
        {
            if (Condition == MothershipCondition.WorkInProgress)
                return PointsRemaining < 0 ? 0 : PointsRemaining;
            if (Condition == MothershipCondition.NotInstalled)
                return InstallCost < 0 ? 0 : InstallCost;
            if (Condition == MothershipCondition.Broken)
                return RepairCost < 0 ? 0 : RepairCost;
            return 0;
        }

        // Points to restore this installed item and every installed descendant to working order.
        // An item that is not installed adds nothing, including its install cost.
        public int InstalledRestorationPoints()
        {
            int total = 0;
            if (Condition == MothershipCondition.Broken)
                total = RepairCost < 0 ? 0 : RepairCost;
            else if (Condition == MothershipCondition.WorkInProgress)
                total = PointsRemaining < 0 ? 0 : PointsRemaining;
            if (Children == null)
                return total;
            for (int i = 0; i < Children.Count; i++)
            {
                MothershipInstallation child = Children[i];
                if (child == null)
                    continue;
                int childPoints = child.InstalledRestorationPoints();
                if (childPoints < 0)
                    childPoints = 0;
                if (total > int.MaxValue - childPoints)
                    return int.MaxValue;
                total += childPoints;
            }
            return total;
        }

        // -1 when the crew has no maintenance points and work remains.
        public static int DaysFor(int points, int maintenancePoints)
        {
            if (points < 0)
                points = 0;
            if (points == 0)
                return 0;
            if (maintenancePoints < 1)
                return -1;
            return (points + maintenancePoints - 1) / maintenancePoints;
        }

        public int EstimatedDays(int maintenancePoints)
        {
            if (Condition == MothershipCondition.WorkingOrder)
                return 0;
            return DaysFor(QuotePoints(), maintenancePoints);
        }

        public static void ClearCatalog()
        {
            Catalog.Clear();
        }

        public static void TakeCatalog(List<MothershipInstallation> roots)
        {
            Catalog.Clear();
            if (roots == null)
                return;
            for (int i = 0; i < roots.Count; i++)
            {
                MothershipInstallation item = roots[i];
                if (item == null)
                    continue;
                item.FinishLoaded();
                Catalog.Add(item);
            }
        }

        public static List<MothershipInstallation> CloneCatalog()
        {
            var copy = new List<MothershipInstallation>();
            for (int i = 0; i < Catalog.Count; i++)
            {
                if (Catalog[i] != null)
                    copy.Add(Catalog[i].Clone());
            }
            return copy;
        }

        public MothershipInstallation Clone()
        {
            var copy = new MothershipInstallation
            {
                Name = Name ?? "",
                Description = Description ?? "",
                State = LabelOf(Condition),
                InstallCost = InstallCost,
                RepairCost = RepairCost,
                InstallCredits = InstallCredits,
                RepairCredits = RepairCredits,
                ChargedCredits = ChargedCredits,
                Condition = Condition,
                PointsRemaining = Condition == MothershipCondition.WorkInProgress ? PointsRemaining : 0,
                BrokenEffects = CopyNames(BrokenEffects),
                FixedEffects = CopyNames(FixedEffects),
                InstallEffects = CopyNames(InstallEffects),
                Installing = Installing,
                Children = new List<MothershipInstallation>()
            };
            if (Children != null)
            {
                for (int i = 0; i < Children.Count; i++)
                {
                    if (Children[i] != null)
                        copy.Children.Add(Children[i].Clone());
                }
            }
            return copy;
        }

        public static MothershipInstallation Find(List<MothershipInstallation> roots, string name)
        {
            if (roots == null || string.IsNullOrEmpty(name))
                return null;
            for (int i = 0; i < roots.Count; i++)
            {
                MothershipInstallation found = FindIn(roots[i], name);
                if (found != null)
                    return found;
            }
            return null;
        }

        public static MothershipInstallation FindWork(List<MothershipInstallation> roots)
        {
            if (roots == null)
                return null;
            for (int i = 0; i < roots.Count; i++)
            {
                MothershipInstallation found = FindWorkIn(roots[i]);
                if (found != null)
                    return found;
            }
            return null;
        }

        // Refused when another installation is already in progress.
        // A zero-cost job goes straight to Working Order.
        // Fixed effects run on entering Working Order. Broken effects run when
        // the item newly counts as broken. Install effects run when an item
        // that was not installed reaches Working Order. The starting YAML state does not.
        public bool SetState(CompanyRecord company, MothershipCondition next)
        {
            if (next == Condition)
                return true;
            if (next == MothershipCondition.WorkInProgress)
            {
                MothershipInstallation other = company == null ? null : FindWork(company.Installations);
                if (other != null && !ReferenceEquals(other, this))
                    return false;
                int cost = Condition == MothershipCondition.NotInstalled ? InstallCost : RepairCost;
                if (cost < 0)
                    cost = 0;
                if (!TryPay(company, out int paid))
                    return false;
                ChargedCredits = paid;
                if (cost == 0)
                    next = MothershipCondition.WorkingOrder;
                else
                {
                    bool newlyBroken = !ActsBroken;
                    bool installing = Condition == MothershipCondition.NotInstalled;
                    Assign(MothershipCondition.WorkInProgress);
                    PointsRemaining = cost;
                    Installing = installing;
                    if (newlyBroken)
                        Apply(company, BrokenEffects);
                    return true;
                }
            }

            if (next == MothershipCondition.WorkingOrder)
            {
                bool installedNow = Condition == MothershipCondition.NotInstalled || Installing;
                Assign(MothershipCondition.WorkingOrder);
                PointsRemaining = 0;
                ChargedCredits = 0;
                Installing = false;
                if (installedNow)
                    Apply(company, InstallEffects);
                Apply(company, FixedEffects);
                return true;
            }

            if (next == MothershipCondition.Broken)
            {
                bool newlyBroken = !ActsBroken;
                Assign(MothershipCondition.Broken);
                PointsRemaining = 0;
                ChargedCredits = 0;
                Installing = false;
                if (newlyBroken)
                    Apply(company, BrokenEffects);
                return true;
            }

            Assign(MothershipCondition.NotInstalled);
            PointsRemaining = 0;
            ChargedCredits = 0;
            Installing = false;
            return true;
        }

        public int JobCredits()
        {
            int credits = Condition == MothershipCondition.NotInstalled ? InstallCredits : RepairCredits;
            if (credits < 0)
                return 0;
            return credits;
        }

        public int CancelRefund()
        {
            if (Condition != MothershipCondition.WorkInProgress)
                return 0;
            int charged = ChargedCredits < 0 ? 0 : ChargedCredits;
            int total = Installing ? InstallCost : RepairCost;
            if (total < 0)
                total = 0;
            if (charged == 0 || total == 0 || PointsRemaining >= total)
                return charged;
            if (PointsRemaining <= 0)
                return 0;
            long refund = ((long)charged * PointsRemaining + total / 2) / total;
            if (refund < 0)
                refund = 0;
            if (refund > charged)
                refund = charged;
            return (int)refund;
        }

        public bool CancelWork(CompanyRecord company)
        {
            if (Condition != MothershipCondition.WorkInProgress)
                return false;
            int refund = CancelRefund();
            bool installing = Installing;
            if (installing)
                UndoJobBreakage(company);
            if (company != null && refund > 0)
            {
                long sum = (long)company.Credits + refund;
                company.Credits = sum > int.MaxValue ? int.MaxValue : (int)sum;
            }
            ChargedCredits = 0;
            if (installing)
                SetState(company, MothershipCondition.NotInstalled);
            else
                SetState(company, MothershipCondition.Broken);
            return true;
        }

        bool TryPay(CompanyRecord company, out int paid)
        {
            paid = JobCredits();
            if (company != null && paid > company.Credits)
            {
                paid = 0;
                return false;
            }
            if (company != null && paid > 0)
                company.Credits -= paid;
            return true;
        }

        void UndoJobBreakage(CompanyRecord company)
        {
            if (company == null || BrokenEffects == null)
                return;
            for (int i = BrokenEffects.Count - 1; i >= 0; i--)
            {
                string undo = EffectRegistry.CompanyUndoName(BrokenEffects[i]);
                if (string.IsNullOrEmpty(undo))
                    continue;
                if (!EffectRegistry.CompanyLevelEffects.TryGetValue(undo, out Action<CompanyRecord> effect) || effect == null)
                    continue;
                effect(company);
            }
        }

        public List<string> CopyFixedEffects()
        {
            return CopyNames(FixedEffects);
        }

        // One line per effect name. Repeats become "Name xN". A single copy keeps the name.
        public static List<string> DisplayEffects(List<string> effects)
        {
            var names = new List<string>();
            var counts = new List<int>();
            if (effects != null)
            {
                for (int i = 0; i < effects.Count; i++)
                {
                    string name = effects[i];
                    if (string.IsNullOrWhiteSpace(name))
                        continue;
                    int found = -1;
                    for (int n = 0; n < names.Count; n++)
                    {
                        if (names[n] == name)
                        {
                            found = n;
                            break;
                        }
                    }
                    if (found < 0)
                    {
                        names.Add(name);
                        counts.Add(1);
                    }
                    else
                        counts[found]++;
                }
            }
            var lines = new List<string>();
            for (int i = 0; i < names.Count; i++)
                lines.Add(counts[i] > 1 ? names[i] + " x" + counts[i] : names[i]);
            return lines;
        }

        public void Spend(CompanyRecord company, int points)
        {
            if (Condition != MothershipCondition.WorkInProgress)
                return;
            if (points < 0)
                points = 0;
            PointsRemaining -= points;
            if (PointsRemaining <= 0)
                SetState(company, MothershipCondition.WorkingOrder);
        }

        void Assign(MothershipCondition next)
        {
            Condition = next;
            State = LabelOf(next);
        }

        void FinishLoaded()
        {
            if (string.IsNullOrWhiteSpace(Name))
                throw new InvalidOperationException("An installation is missing a name.");
            if (Description == null)
                Description = "";
            if (!TryParseState(State, out MothershipCondition parsed))
                throw new InvalidOperationException("Installation '" + Name + "' has state '" + (State ?? "") + "'.");
            Condition = parsed;
            State = LabelOf(parsed);
            if (PointsRemaining < 0)
                PointsRemaining = 0;
            if (InstallCredits < 0)
                InstallCredits = 0;
            if (RepairCredits < 0)
                RepairCredits = 0;
            if (ChargedCredits < 0)
                ChargedCredits = 0;
            if (Condition != MothershipCondition.WorkInProgress)
            {
                PointsRemaining = 0;
                ChargedCredits = 0;
            }
            BrokenEffects = CopyNames(BrokenEffects);
            FixedEffects = CopyNames(FixedEffects);
            InstallEffects = CopyNames(InstallEffects);
            RequireKnown(BrokenEffects, Name, "broken");
            RequireKnown(FixedEffects, Name, "fixed");
            RequireKnown(InstallEffects, Name, "install");
            if (Condition != MothershipCondition.WorkInProgress)
                Installing = false;
            if (Children == null)
                Children = new List<MothershipInstallation>();
            for (int i = 0; i < Children.Count; i++)
            {
                MothershipInstallation child = Children[i];
                if (child == null)
                    continue;
                child.FinishLoaded();
            }
        }

        static void RequireKnown(List<string> effects, string name, string which)
        {
            if (effects == null)
                return;
            for (int i = 0; i < effects.Count; i++)
            {
                string key = effects[i];
                if (string.IsNullOrWhiteSpace(key))
                    continue;
                if (!EffectRegistry.CompanyLevelEffects.ContainsKey(key))
                    throw new InvalidOperationException("Installation '" + name + "' " + which + " effect '" + key + "' was not found.");
            }
        }

        static void Apply(CompanyRecord company, List<string> effects)
        {
            if (company == null || effects == null)
                return;
            for (int i = 0; i < effects.Count; i++)
            {
                string key = effects[i];
                if (string.IsNullOrWhiteSpace(key))
                    continue;
                if (!EffectRegistry.CompanyLevelEffects.TryGetValue(key, out Action<CompanyRecord> effect) || effect == null)
                    throw new InvalidOperationException("Action key '" + key + "' was not found in ActionRegistry.AllActions.");
                effect(company);
            }
        }

        static List<string> CopyNames(List<string> source)
        {
            var copy = new List<string>();
            if (source == null)
                return copy;
            for (int i = 0; i < source.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(source[i]))
                    copy.Add(source[i]);
            }
            return copy;
        }

        static MothershipInstallation FindIn(MothershipInstallation item, string name)
        {
            if (item == null)
                return null;
            if (item.Name == name)
                return item;
            if (item.Children == null)
                return null;
            for (int i = 0; i < item.Children.Count; i++)
            {
                MothershipInstallation found = FindIn(item.Children[i], name);
                if (found != null)
                    return found;
            }
            return null;
        }

        public static int CountBroken(List<MothershipInstallation> nodes)
        {
            if (nodes == null)
                return 0;
            int count = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                MothershipInstallation item = nodes[i];
                if (item == null)
                    continue;
                if (item.Condition == MothershipCondition.Broken)
                    count++;
                count += CountBroken(item.Children);
            }
            return count;
        }

        // A leaf in Working Order. Broken, work in progress, and not installed do not count.
        public static bool HasWorkingLeaf(List<MothershipInstallation> nodes)
        {
            if (nodes == null)
                return false;
            for (int i = 0; i < nodes.Count; i++)
            {
                MothershipInstallation item = nodes[i];
                if (item == null)
                    continue;
                if (item.Children == null || item.Children.Count == 0)
                {
                    if (item.Condition == MothershipCondition.WorkingOrder)
                        return true;
                    continue;
                }
                if (HasWorkingLeaf(item.Children))
                    return true;
            }
            return false;
        }

        // At least one named broken effect. An empty list does not count.
        public bool HasBreakageEffects()
        {
            if (BrokenEffects == null)
                return false;
            for (int i = 0; i < BrokenEffects.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(BrokenEffects[i]))
                    return true;
            }
            return false;
        }

        // Working Order installations with a broken effect, including parents.
        // Breaking a parent does not change its children.
        public static void CollectBreakable(List<MothershipInstallation> nodes, List<MothershipInstallation> found)
        {
            if (nodes == null || found == null)
                return;
            for (int i = 0; i < nodes.Count; i++)
            {
                MothershipInstallation item = nodes[i];
                if (item == null)
                    continue;
                if (item.Condition == MothershipCondition.WorkingOrder && item.HasBreakageEffects())
                    found.Add(item);
                CollectBreakable(item.Children, found);
            }
        }

        static MothershipInstallation FindWorkIn(MothershipInstallation item)
        {
            if (item == null)
                return null;
            if (item.Condition == MothershipCondition.WorkInProgress)
                return item;
            if (item.Children == null)
                return null;
            for (int i = 0; i < item.Children.Count; i++)
            {
                MothershipInstallation found = FindWorkIn(item.Children[i]);
                if (found != null)
                    return found;
            }
            return null;
        }
    }
}
