using System;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Dutchman.Export
{
    /// <summary>Inventor's library, as installed on this computer, doesn't declare the member. No other error has this type.</summary>
    public sealed class MissingInteropMemberException : InvalidOperationException
    {
        public MissingInteropMemberException(string message) : base(message) { }
    }

    /// <summary>
    /// Reads members by name that a newer Inventor library may no longer have, so the add-in compiles with and without them.
    ///
    /// The name is looked up on the library's own interface, not through IDispatch. The call is then the one the compiler
    /// would write: the same COM interface, the same types, enums as enums, and output arguments written back. That holds
    /// for .NET Framework and .NET 8. IDispatch differs: Inventor 2016 hides members there that its library has
    /// (FlangeDefinition.Edges, ToExtent.ToEntity), and gives enums as plain numbers.
    ///
    /// Whether a member exists is asked of the library, so an error from Inventor never counts as "not there".
    /// </summary>
    public static class InteropMember
    {
        public static bool Has(Type type, string name) { return Find(type, name) != null; }

        /// <summary>The type the library declares for a member. For types that older libraries lack, which code can't name.</summary>
        public static Type TypeOf(Type type, string name) { return Require(type, name).ReturnType; }

        /// <summary>
        /// Reads a property, a property with arguments, or a method. Output arguments come back in the arguments array.
        /// An error from the member itself is thrown as it is, without a reflection wrapper.
        /// </summary>
        public static object Read(Type type, object source, string name, params object[] arguments)
        {
            MethodInfo member = Require(type, name);
            if (source == null) throw new InvalidOperationException("cannot read " + name + " from a null object");
            try { return member.Invoke(source, arguments); }
            catch (TargetInvocationException ex)
            {
                if (ex.InnerException == null) throw;
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // never reached; the compiler can't know that
            }
        }

        /// <summary>
        /// Reads the first of the names that the library has. Null and errors are that member's answer: they never lead to
        /// the next name.
        /// </summary>
        public static object ReadFirst(Type type, object source, params string[] names)
        {
            foreach (string name in names)
                if (Has(type, name)) return Read(type, source, name);
            throw Missing(type, string.Join(" or ", names));
        }

        public static MissingInteropMemberException Missing(Type type, string names)
        {
            return new MissingInteropMemberException("Inventor's library has no " + type.Name + "." + names);
        }

        private static MethodInfo Require(Type type, string name)
        {
            MethodInfo member = Find(type, name);
            if (member == null) throw Missing(type, name);
            return member;
        }

        // An interface doesn't list what it inherits. Inventor's Document, for one, gets its members from another interface.
        private static MethodInfo Find(Type type, string name)
        {
            MethodInfo member = Declared(type, name);
            if (member != null) return member;
            foreach (Type inherited in type.GetInterfaces())
            {
                member = Declared(inherited, name);
                if (member != null) return member;
            }
            return null;
        }

        private static MethodInfo Declared(Type type, string name)
        {
            PropertyInfo property = type.GetProperty(name);
            return property != null ? property.GetGetMethod() : type.GetMethod(name);
        }
    }
}
