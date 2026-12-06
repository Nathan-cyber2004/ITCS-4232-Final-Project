using TMPro;
using UnityEngine;

public class AmmoText : MonoBehaviour
{
    [SerializeField] private PlayerMovement player;
    [SerializeField] private TextMeshProUGUI text;

    private void Awake()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerMovement>();
        }

        if (text == null)
        {
            text = GetComponent<TextMeshProUGUI>();
        }
    }

    private void Start()
    {
        if (player == null)
        {
            Debug.LogError("AmmoText could not find the player.", this);
        }

        if (text == null)
        {
            Debug.LogError("AmmoText requires a TextMeshProUGUI component.", this);
        }

        UpdateAmmoText();
    }

    private void Update()
    {
        UpdateAmmoText();
    }

    public void UpdateAmmoText()
    {
        if (text == null || player == null)
        {
            return;
        }

        text.text = player.HasWeapon
            ? $"{player.EquippedWeaponName}: {player.CurrentClip} / {player.ClipSize} | {player.CurrentAmmo} / {player.MaxAmmo}"
            : "No weapon";
    }
}
