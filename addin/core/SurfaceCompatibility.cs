using System;

namespace Dutchman.Export
{
    public static class SurfaceCompatibility
    {
        // Distance is the total thickness, including symmetric mode, as in surface.thicken.
        public static JObj Thicken(string id, string name, bool suppressed, double distanceMm,
            int direction, int operation, bool chain, bool blending, JArr sources)
        {
            if (operation != 20485) throw new InvalidOperationException("ThickenFeature: only new-body surface thicken is mapped here; Operation=" + operation);
            if (direction != 20993 && direction != 20994 && direction != 20995)
                throw new InvalidOperationException("ThickenFeature: unsupported Direction=" + direction);
            if (!(distanceMm > 0) || Double.IsInfinity(distanceMm))
                throw new InvalidOperationException("ThickenFeature: Distance must be finite and positive");
            if (chain || blending) throw new InvalidOperationException("ThickenFeature: AutomaticFaceChain or AutomaticBlending changes the selected surface");
            // Separate face copies cannot preserve adjacency for multi-face inputs.
            if (sources == null || sources.Count != 1)
                throw new InvalidOperationException("ThickenFeature: exactly one source face required; multi-face sewing is not mapped");
            JObj source = sources[0] as JObj;
            if (source == null || String.IsNullOrEmpty(source.Get("body") as string) || !(source.Get("point") is JArr))
                throw new InvalidOperationException("ThickenFeature: named source body and face point required");
            string surface = id + "_thicken_surface";
            JObj copy = new JObj().Add("body", source.Get("body")).Add("point", source.Get("point")).Add("body_name", surface);
            return new JObj().Add("id", id).Add("name", name).Add("kind", "thicken")
                .Add("suppressed", suppressed).Add("surface_bodies", new JArr(surface))
                .Add("source_faces", new JArr(copy)).Add("remove_source_faces", true).Add("thickness_mm", direction == 20994 ? -distanceMm : distanceMm)
                .Add("symmetric", direction == 20995).Add("operation", "new");
        }

        public static string Refusal(string type)
        {
            return type + ": no verified exact surface replay; boundary loops, continuity, sewing tolerance, solid regions, and trim/extend tools must be preserved; refused by name";
        }
    }
}
