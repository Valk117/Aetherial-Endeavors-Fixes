using System;
using System.Linq;

namespace AetherialEndeavorsFixes
{
    internal static class RunicBarrierEffects
    {
        // Build with the donor's original NONE behavior before removing the old
        // owned group. Override would recursively replace its four ExtraEffects
        // children, which deliberately have the same name and distinct conditions.
        internal static T Refresh<T>(Func<T[]> ownedGroups, Func<T> create, Action<T> remove) where T : class
        {
            var previous = ownedGroups();
            T fresh;
            try
            {
                fresh = create();
                if (fresh == null || !ownedGroups().Any(x => ReferenceEquals(x, fresh)))
                    throw new InvalidOperationException("Runic Barrier effect group was not created under the rune.");
            }
            catch
            {
                // Creation can fail after allocating the root. Remove only new
                // partial groups; the previous working group remains available.
                foreach (var partial in ownedGroups().Where(x => !previous.Any(p => ReferenceEquals(p, x))))
                    remove(partial);
                throw;
            }
            foreach (var old in previous)
                if (!ReferenceEquals(old, fresh)) remove(old);
            return fresh;
        }
    }
}
