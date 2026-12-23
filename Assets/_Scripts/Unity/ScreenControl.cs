using System.Collections.Generic;
using UnityEngine;

namespace MtgPaiGow.Client
{
    /// <summary>The screens of the app. (Named AppScreen because UnityEngine.Screen would be shadowed by a type called Screen.)</summary>
    public enum AppScreen { Loading, Home, Collection, WonderPick, SetSelect, PackCarousel, PackOpening, Reveal, Overview, Battle }

    /// <summary>
    /// Keeps exactly one screen active. Each screen is one or more root objects; <see cref="Show"/> switches all others off.
    /// Usage: <c>screens.Register(AppScreen.Collection, collectionView.gameObject); screens.Show(AppScreen.Collection);</c>
    /// </summary>
    public class ScreenControl
    {
        private readonly Dictionary<AppScreen, GameObject[]> _roots = new Dictionary<AppScreen, GameObject[]>();

        /// <summary>The screen shown last.</summary>
        public AppScreen Current { get; private set; } = AppScreen.Loading;

        /// <summary>Declares which objects belong to a screen.</summary>
        public void Register(AppScreen screen, params GameObject[] roots) => _roots[screen] = roots;

        /// <summary>Activates the objects of <paramref name="screen"/> and deactivates those of every other screen.</summary>
        public void Show(AppScreen screen)
        {
            Current = screen;
            foreach (var pair in _roots)
                if (pair.Key != screen) SetAll(pair.Value, false);
            if (_roots.TryGetValue(screen, out var own)) SetAll(own, true); // after the others: a shared object stays on
        }

        private static void SetAll(GameObject[] roots, bool active)
        {
            foreach (var root in roots) if (root != null) root.SetActive(active);
        }
    }
}
