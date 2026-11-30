using UnityEngine;

public static class SwordKit
{
    public enum Style { Santa, Grinch }

    // The blade points along the sword's local +Y.
    public static Transform Build(Transform parent, Vector3 localPos, Vector3 localEuler,
                                  float scale, Style style)
    {
        bool santa = style == Style.Santa;

        GameObject go = new GameObject(santa ? "SantaSword" : "GrinchSword");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = Vector3.one * scale;
        Transform t = go.transform;

        Color blade = santa ? new Color(0.88f, 0.92f, 0.97f) : new Color(0.22f, 0.28f, 0.24f);
        Color guard = santa ? new Color(1f, 0.82f, 0.2f) : new Color(0.35f, 0.10f, 0.40f);
        Color grip = santa ? new Color(0.82f, 0.10f, 0.15f) : new Color(0.08f, 0.06f, 0.08f);
        Color pommel = santa ? new Color(1f, 0.82f, 0.2f) : new Color(0.55f, 0.85f, 0.2f);

        PresentBuilder.MakePart(t, PrimitiveType.Cylinder, Vector3.zero,
            new Vector3(0.07f, 0.15f, 0.07f), Vector3.zero, grip);
        PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(0f, -0.17f, 0f),
            Vector3.one * 0.13f, Vector3.zero, pommel);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.17f, 0f),
            new Vector3(0.42f, 0.07f, 0.12f), Vector3.zero, guard);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.7f, 0f),
            new Vector3(0.12f, 1f, 0.03f), Vector3.zero, blade);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 1.2f, 0f),
            new Vector3(0.085f, 0.085f, 0.03f), new Vector3(0f, 0f, 45f), blade);

        if (santa)
        {
            // Candy-cane stripes on the grip and a shiny line down the blade
            PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(0f, 0.07f, 0f),
                new Vector3(0.08f, 0.03f, 0.08f), Vector3.zero, Color.white);
            PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(0f, -0.07f, 0f),
                new Vector3(0.08f, 0.03f, 0.08f), Vector3.zero, Color.white);
            PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.7f, 0.012f),
                new Vector3(0.035f, 0.95f, 0.03f), Vector3.zero, Color.white);
        }
        else
        {
            // Jagged teeth along both edges and a glowing green core
            for (int i = 0; i < 4; i++)
            {
                float y = 0.4f + i * 0.2f;

                PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0.07f, y, 0f),
                    new Vector3(0.1f, 0.1f, 0.03f), new Vector3(0f, 0f, 45f), blade);
                PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(-0.07f, y + 0.1f, 0f),
                    new Vector3(0.1f, 0.1f, 0.03f), new Vector3(0f, 0f, 45f), blade);
            }

            Color glowColor = new Color(0.5f, 1f, 0.2f);
            GameObject core = PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.7f, 0.015f),
                new Vector3(0.03f, 0.9f, 0.03f), Vector3.zero, glowColor);
            DecorKit.Glow(core, glowColor, 2f);
        }

        return t;
    }
}