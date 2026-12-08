using TMPro;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Beta-0: shows "Beta <version>" from the build's bundle version, so a new build never shows an old number.
    [RequireComponent(typeof(TMP_Text))]
    public sealed class FrontendVersionLabel : MonoBehaviour
    {
        private void OnEnable() => GetComponent<TMP_Text>().text = BetaSiteLinks.VersionLabel;
    }
}
