using System;
using System.Reflection;

namespace Dutchman.Export
{
    public static class FlangeCompatibility
    {
        // COM objects often report __ComObject as their runtime type. Query the
        // installed interop interfaces instead of guessing a dispatch member name.
        public static bool ReadFlip(object extent, Type directionEnum, Type[] interfaces)
        {
            if (extent == null || directionEnum == null || !directionEnum.IsEnum)
                throw new InvalidOperationException("flange direction metadata or HeightExtent unavailable");
            PropertyInfo getter = null;
            foreach (Type type in interfaces)
            {
                if (!type.IsInterface) continue;
                foreach (PropertyInfo property in type.GetProperties())
                {
                    if (property.PropertyType != directionEnum || !property.CanRead
                        || property.GetIndexParameters().Length != 0) continue;
                    if (!type.IsInstanceOfType(extent)) continue;
                    if (getter != null && getter.Name != property.Name)
                        throw new InvalidOperationException("flange direction ambiguous: " + getter.Name + ", " + property.Name);
                    getter = property;
                }
            }
            if (getter == null)
                throw new InvalidOperationException("flange direction unavailable: HeightExtent exposes no readable PartFeatureExtentDirectionEnum getter");
            object value;
            try { value = getter.GetValue(extent, null); }
            catch (Exception ex) { throw new InvalidOperationException("flange direction getter "
                + getter.DeclaringType.Name + "." + getter.Name + " unreadable", ex); }
            if (value == null)
                throw new InvalidOperationException("flange direction getter returned null");
            long direction = Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
            if (direction == 20993) return false; // kPositiveExtentDirection
            if (direction == 20994) return true;  // kNegativeExtentDirection
            throw new InvalidOperationException("flange direction has no exact mapping: " + value);
        }
    }
}
