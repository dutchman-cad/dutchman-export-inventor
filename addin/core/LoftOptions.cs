using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>
    /// Which of Inventor's loft options SolidCraft's loft can say, and which options it takes together.
    /// The table is in docs/inventor-loft-mapping.md. Anything unknown is refused.
    /// </summary>
    public static class LoftOptions
    {
        public const int MaxRails = 16;

        private static InvalidOperationException Refuse(string why) { return new InvalidOperationException("LoftFeature: " + why); }

        public static void Topology(string type, bool closed, bool centerline)
        {
            if (closed)
                throw Refuse("Closed joins the last section to the first; SolidCraft's loft has no option for that, and a loft"
                    + " that ends on its first section again would have a seam Inventor's doesn't have");
            if (type == "kLoftWithAreaGraphSections")
                throw Refuse("LoftType " + type + " sets the area along the center line; SolidCraft's loft has no option for that");
            if (type != "kRegularLoft" && type != "kLoftWithRails" && type != "kLoftWithCenterline")
                throw Refuse("LoftType " + type + " has no exact mapping");
            if (centerline && type != "kLoftWithCenterline") throw Refuse("Centerline is non-null for " + type);
            if (!centerline && type == "kLoftWithCenterline") throw Refuse("Centerline is null for " + type);
        }

        /// <summary>Whether an end leaves its section tangent to the faces beside it. False is a free end; anything else throws.</summary>
        public static bool Tangent(string what, string condition, bool point)
        {
            string head = what + " end condition " + condition;
            switch (condition)
            {
                case "kFreeLoftCondition": return false;
                case "kSharpPointLoftCondition":
                    if (point) return false;
                    throw Refuse(head + " on a section that isn't a point");
                case "kTangentLoftCondition":
                    if (!point) return true;
                    throw Refuse(head + " at a point: SolidCraft's dome also turns the loft square to its other section, and has no weight");
                case "kSmoothLoftCondition":
                    throw Refuse(head + " has no verified mapping: how Inventor continues the curvature isn't documented");
                case "kDirectionLoftCondition":
                case "kAngleLoftCondition":
                    throw Refuse(head + " has no exact mapping: Inventor measures the angle from the section's plane, SolidCraft from the"
                        + " direction the loft has without it, and the two don't define the weight the same way");
                default: throw Refuse(head + " has no exact mapping");
            }
        }

        /// <summary>
        /// SolidCraft's g1 end has no weight of its own. Only Inventor's default weight can stand for that.
        /// The warning says that the two haven't been compared.
        /// </summary>
        public static string TangentNote(string name, string what, double weight, bool reversed)
        {
            if (!(Math.Abs(weight - 1) <= 1e-9))
                throw Refuse(what + " is tangent with weight " + weight.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                    + "; SolidCraft's tangent end has no weight");
            if (reversed) throw Refuse(what + " is tangent with its direction reversed, which has no mapping");
            return "Info: " + name + ": " + what + " is tangent with weight 1. SolidCraft's tangent end may bulge differently;"
                + " compare the finished body";
        }

        /// <summary>The combinations SolidCraft's loft refuses. Checked here so that the script never stops at one.</summary>
        public static void Together(IList<LoftSectionRead> sections, int rails, bool centerline, bool mapPoints, bool tangent)
        {
            if (sections.Count < 2 || sections.Count > 50) throw Refuse("needs 2 to 50 sections, found " + sections.Count);
            int loops = 0;
            bool point = false;
            for (int i = 0; i < sections.Count; i++)
            {
                if (sections[i].IsPoint)
                {
                    if (i > 0 && i < sections.Count - 1) throw Refuse("section " + (i + 1) + " is a point between two other sections");
                    if (point) throw Refuse("both ends are points");
                    point = true;
                    continue;
                }
                if (loops == 0) loops = sections[i].Loops;
                else if (sections[i].Loops != loops) throw Refuse("the sections have different numbers of holes");
            }
            bool holes = loops > 1;
            if (point && holes) throw Refuse("a section with holes ends in a point");
            if (point && centerline) throw Refuse("a center line together with a point section");
            if (point && mapPoints) throw Refuse("map points together with a point section");
            if (point && tangent) throw Refuse("a tangent end together with a point section");
            if (rails > MaxRails) throw Refuse("has " + rails + " rails; SolidCraft takes " + MaxRails);
            if (rails > 0 && holes) throw Refuse("rails together with sections that have holes");
            if (rails > 0 && centerline) throw Refuse("rails and a center line together have no exact mapping");
            if (rails > 0 && tangent) throw Refuse("rails together with a tangent end have no verified mapping");
            if (centerline && holes) throw Refuse("a center line together with sections that have holes");
            if (centerline && mapPoints) throw Refuse("a center line together with map points");
            if (centerline && tangent) throw Refuse("a center line together with a tangent end");
            if (mapPoints && tangent) throw Refuse("map points together with a tangent end");
            if (mapPoints && holes) throw Refuse("map points together with sections that have holes");
            if (tangent && holes) throw Refuse("a tangent end together with sections that have holes");
        }

        /// <summary>SolidCraft's continuity, or null when both ends are free.</summary>
        public static JArr Continuity(bool first, bool last)
        {
            return first || last ? new JArr(first ? "g1" : "g0", last ? "g1" : "g0") : null;
        }
    }
}
