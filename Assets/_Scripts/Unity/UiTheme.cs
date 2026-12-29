using TMPro;
using UnityEngine;

namespace MtgPaiGow.Client
{
    // The sprites of the look, as one asset. Sprites cannot be loaded by path at runtime, so they are dragged in here
    // (Assets/Data/UiTheme.asset) and components that need them hold a reference to this asset.
    [CreateAssetMenu(menuName = "Pack Battler/UI Theme")]
    public class UiTheme : ScriptableObject
    {
        [Header("Frames (9-slice)")]
        public Sprite panelPlain;
        public Sprite panelCut;     // cut corners: buttons
        public Sprite panelDouble;
        public Sprite panelGlass;   // semi-transparent: banners
        public Sprite borderDouble;

        [Header("Icons (white, tinted in code)")]
        public Sprite iconHome, iconCards, iconShuffle, iconBattle;
        public Sprite iconGear;     // settings button in the top bar
        public Sprite iconEnergy;   // one point of Wonder Pick energy in the top bar
        public Sprite[] iconRarity; // in Rarity order: circle, diamond, hexagon, star. Shape carries the rarity, colour only supports it

        [Header("Fonts")]
        public TMP_FontAsset titleFont;      // Cinzel (OFL): titles, buttons, tabs; small text stays in the plain default font

        [Header("Texts")]
        public TextAsset textDe, textEn; // Data/Localization/de.txt and en.txt, read by Loc

        public TextAsset setList;        // Data/sets.txt, read by SetList
        public TextAsset cardWords;      // Data/card-words.txt, read by CardNotes
        public TextAsset[] cardNotes;    // Data/card-notes/<set>.txt, one per set

        [Header("Light and particles")]
        public Sprite softGlow;     // soft round blob
        public Sprite ring;         // faint rune circle
        public Material packPiece; // Data/PackPiece.mat: the two halves of a torn pack (back of the foil, glowing rim)
        public Material packGloss; // foil crinkles and pointer highlight over the pack art
        public Material cardInner, badgePill; // cardInner: smaller corner radius for pictures inset in a frame; badgePill: round-ended label background
        public Material cardPlain, holoRare, holoMythic; // cardPlain: rounded corners only; holo*: // holographic foil shader materials for rare / mythic card pictures
        public Material smoothPanel; // Data/SmoothPanel.mat: rounded gradient panels drawn by the SmoothPanel shader
        public Texture2D tableSurface; // seamless stone of the battle table (NeuroVectoring kit, CC0)
        public Sprite lightRing;    // a ring of light that expands (reveal effects)
        public Sprite[] sparkles;   // little stars
    }
}
