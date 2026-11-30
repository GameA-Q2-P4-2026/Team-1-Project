using TMPro;
using UnityEngine;

public class SleepingWho : Interactable
{
    public string whoName = "Who";
    public int presentsToGive = 1;
    public Transform giftSpot;
    public TextMeshPro zText;

    private bool received = false;
    private Vector3 zStart;
    private bool zSet = false;

    public override void Interact()
    {
        if (received)
        {
            return;
        }

        GameManager gm = GameManager.Instance;

        if (gm == null || gm.currentStage != GameManager.GameStage.DeliveringPresents)
        {
            return;
        }

        received = true;

        int before = gm.presentsDelivered;

        for (int i = 0; i < presentsToGive; i++)
        {
            gm.DeliverPresent();
        }

        int given = gm.presentsDelivered - before;

        for (int i = 0; i < given; i++)
        {
            SpawnGift();
        }

        if (zText != null)
        {
            zText.text = "Thank you!";
            zText.color = new Color(0.6f, 1f, 0.6f);
        }

        GameHUD.Say("Shh! A present for " + whoName + "  (" + gm.presentsDelivered + "/" +
                    gm.totalPresents + ")", new Color(0.6f, 1f, 0.6f), 3f);
    }

    private void SpawnGift()
    {
        if (giftSpot == null)
        {
            return;
        }

        Vector3 size = new Vector3(0.5f, 0.45f, 0.5f);
        Color boxColor = Color.HSVToRGB(Random.value, 0.8f, 0.9f);

        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = "DeliveredGift";
        Destroy(box.GetComponent<Collider>());
        box.transform.SetParent(giftSpot, false);
        box.transform.localPosition = new Vector3(Random.Range(-0.4f, 0.4f), size.y * 0.5f, Random.Range(-0.2f, 0.2f));
        box.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        box.transform.localScale = size;
        box.GetComponent<Renderer>().material.color = boxColor;

        GameObject rib = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(rib.GetComponent<Collider>());
        rib.transform.SetParent(box.transform, false);
        rib.transform.localScale = new Vector3(0.2f, 1.04f, 1.04f);
        rib.GetComponent<Renderer>().material.color = Color.white;
    }

    private void Update()
    {
        if (zText == null)
        {
            return;
        }

        if (!zSet)
        {
            zStart = zText.transform.position;
            zSet = true;
        }

        Vector3 p = zStart;
        p.y += Mathf.Sin(Time.time * 1.5f + zStart.x) * 0.15f;
        zText.transform.position = p;

        if (Camera.main != null)
        {
            Vector3 away = zText.transform.position - Camera.main.transform.position;

            if (away.sqrMagnitude > 0.01f)
            {
                zText.transform.rotation = Quaternion.LookRotation(away);
            }
        }
    }
}