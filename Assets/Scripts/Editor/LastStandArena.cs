using UnityEngine;

namespace LastStandEditor
{
    public static partial class LastStandProject
    {
        static void BuildArena(Transform solid, Transform art, bool outpost)
        {
            float width = outpost ? 42 : 36;
            float depth = outpost ? 68 : 54;
            string ground = outpost ? "Sand" : "Asphalt";
            string walls = outpost ? "Olive Dark" : "Metal";
            Box("Walkable floor", solid, new Vector3(0, -.3f, 0), new Vector3(width + 1, .6f, depth + 1), ground);
            Box("Base terrain", art, new Vector3(0, -.42f, 0), new Vector3(165, .3f, 165), outpost ? "Sand Dark" : "Asphalt", false);
            Box("North perimeter", solid, new Vector3(0, 2, depth / 2), new Vector3(width, 4, .55f), walls);
            Box("South perimeter", solid, new Vector3(0, 2, -depth / 2), new Vector3(width, 4, .55f), walls);
            for (int side = -1; side <= 1; side += 2)
                Box("Side perimeter", solid, new Vector3(side * width / 2, 2, 0), new Vector3(.55f, 4, depth), walls);

            for (float z = -depth / 2 + 2; z < depth / 2; z += 4)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (width / 2 - .28f);
                    Box("Structural steel", art, new Vector3(x, 2.2f, z), new Vector3(.35f, 4.4f, .42f), "Black", false);
                    Box("Wall panel", art, new Vector3(x - side * .18f, 1.1f, z + 1.8f), new Vector3(.05f, 1.44f, 3.28f),
                        outpost ? "Olive" : "Steel", false);
                    Box("Route paint", art, new Vector3(side * 2.72f, .011f, z), new Vector3(.108f, .018f, 1.7f),
                        outpost ? "Concrete" : "Steel", false);
                }
            }

            if (outpost) CreateOutpost(solid, art);
            else CreateWarehouse(solid, art);

            float far = depth / 2 - .32f;
            for (int i = -3; i <= 3; i++)
            {
                if (i == 0) continue;
                Vector3 panel = new(i * 5f, 2.1f, far);
                Box("End wall recess", art, panel, new Vector3(4.48f, 3.33f, .12f), "Black", false);
                Box("End wall metal", art, panel + new Vector3(0, -.25f, -.065f), new Vector3(4.21f, 2.42f, .13f), walls, false);
                Box("Bulkhead light", art, new Vector3(panel.x, 3.45f, panel.z - .18f), new Vector3(.91f, .078f, .12f), "Amber", false);
            }
        }

        static void CreateWarehouse(Transform solid, Transform art)
        {
            Box("Roof slab", art, new Vector3(0, 8.2f, 0), new Vector3(36, .45f, 54), "Black", false);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Upper cladding", art, new Vector3(side * 18, 6, 0), new Vector3(.43f, 4.6f, 54), "Black", false);
                for (int z = -24; z < 24; z += 6)
                {
                    Box("Frosted clerestory", art, new Vector3(side * 17.74f, 5.55f, z), new Vector3(.09f, 1.04f, 4.7f), "Mint", false);
                    Box("Curb", art, new Vector3(side * 16.6f, .014f, z), new Vector3(.18f, .02f, 4.9f), "Amber", false);
                }
            }

            Box("North gable", art, new Vector3(0, 6.25f, 27), new Vector3(36, 4.5f, .42f), "Black", false);
            Box("South gable", art, new Vector3(0, 6.25f, -27), new Vector3(36, 4.5f, .42f), "Black", false);
            Sign("W A R E H O U S E    /    0 1", art, new Vector3(0, 5.3f, 26.65f), .10f, "#D4F2F1");
            for (int z = -24; z <= 24; z += 8)
            {
                Box("Roof truss", art, new Vector3(0, 7.45f, z), new Vector3(35.5f, .32f, .38f), "Steel", false);
                Box("Pendant channel", art, new Vector3(0, 7.05f, z), new Vector3(6.7f, .25f, .53f), "Black", false);
                Box("Pendant LED", art, new Vector3(0, 6.91f, z), new Vector3(6.4f, .035f, .32f), z < 0 ? "Amber" : "Mint", false);
                if (z % 16 == 0)
                    PointLight(art, new Vector3(0, 6.55f, z), z < 0 ? "#FFC083" : "#ACF4FF", 23, 18);
            }

            Container(solid, art, new Vector3(-8, 0, 6), new Vector3(5.1f, 2.95f, 9.7f), "Cargo", "FREIGHT  04");
            Container(solid, art, new Vector3(8.9f, 0, 14.4f), new Vector3(5.2f, 3.15f, 7.1f), "Metal", "FREIGHT  09");
            Container(solid, art, new Vector3(11.1f, 0, -9), new Vector3(4.5f, 2.6f, 6), "Cargo Dark", "FREIGHT  16");
            Container(solid, art, new Vector3(-12f, 0, -7.5f), new Vector3(3.7f, 2.05f, 4.2f), "Metal", "FREIGHT  02");
            Crate(solid, art, new Vector3(-5, 0, 17.3f), 1.4f, "Cargo");
            Crate(solid, art, new Vector3(5.8f, 0, -1), 1.45f, "Concrete");
            Crate(solid, art, new Vector3(-4.8f, 0, -6), 1.12f, "Cargo Dark");
            Crate(solid, art, new Vector3(5.2f, 0, 5), .95f, "Cargo");

            for (int i = 0; i < 10; i++)
            {
                float x = -4.5f + i;
                GameObject stripe = Box("Loading stripe", art, new Vector3(x, .018f, -15.3f),
                    new Vector3(.61f, .025f, .13f), "Amber", false);
                stripe.transform.localRotation = Quaternion.Euler(0, -34, 0);
            }
        }

        static void CreateOutpost(Transform solid, Transform art)
        {
            Sign("R E L A Y    O U T P O S T    /    0 2", art, new Vector3(0, 5.7f, 33.59f), .105f, "#ECF0C9");
            var random = new System.Random(47);
            for (int i = 0; i < 29; i++)
            {
                float x = -74 + i * 5.3f;
                float y = 1.1f + (float)random.NextDouble() * 4.1f;
                float z = 45 + (float)random.NextDouble() * 25;
                GameObject ridge = Box("Distant ridge", art, new Vector3(x, -.1f, z),
                    new Vector3(7 + i % 6, y * 4, 6 + i % 4), i % 4 == 0 ? "Sand" : "Sand Dark", false);
                ridge.transform.rotation = Quaternion.Euler(4 + i % 13, i * 21, -20 + i % 6 * 7);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                for (int z = -30; z <= 30; z += 10)
                {
                    float x = side * 20.55f;
                    Box("Fence post", art, new Vector3(x, 3.16f, z), new Vector3(.17f, 2.85f, .2f), "Steel", false);
                    Box("Fence top rail", art, new Vector3(x, 4.48f, z), new Vector3(.07f, .07f, 9.9f), "Steel", false);
                    for (int link = -4; link <= 4; link++)
                    {
                        var brace = Box("Fence wire", art, new Vector3(x, 4.06f, z + link), new Vector3(.041f, .041f, 1.55f), "Steel", false);
                        brace.transform.localRotation = Quaternion.Euler(41, 0, 0);
                    }
                }

                float mastX = side * 15;
                Box("Relay mast", art, new Vector3(mastX, 3.8f, 31), new Vector3(.38f, 7.6f, .38f), "Black", false);
                Box("Antenna crossbar", art, new Vector3(mastX, 7.25f, 31), new Vector3(2.5f, .16f, .21f), "Steel", false);
                for (int i = -1; i <= 1; i++)
                    Box("Antenna element", art, new Vector3(mastX + i * .95f, 7.9f, 31), new Vector3(.06f, 1.3f, .08f), "Steel", false);
                Box("Mast indicator", art, new Vector3(mastX, 8.6f, 31), new Vector3(.145f, .22f, .145f), "Red", false);
            }

            Container(solid, art, new Vector3(-11, 0, 4), new Vector3(6.3f, 3.1f, 13), "Olive", "COMMS  /  A");
            Container(solid, art, new Vector3(10.2f, 0, 9.5f), new Vector3(5.5f, 3.6f, 11.3f), "Olive Dark", "COMMS  /  B");
            Container(solid, art, new Vector3(-7.5f, 0, 22), new Vector3(4.7f, 2.65f, 5.5f), "Cargo Dark", "STORES");
            Container(solid, art, new Vector3(11, 0, -7), new Vector3(4.4f, 2.8f, 5.8f), "Metal", "GENERATOR");
            Crate(solid, art, new Vector3(-5, 0, -12), 1.65f, "Olive");
            Crate(solid, art, new Vector3(4.8f, 0, 15.8f), 1.35f, "Cargo Dark");
            Crate(solid, art, new Vector3(6.9f, 0, 23f), 1.65f, "Olive");
            Crate(solid, art, new Vector3(-5.4f, 0, 11.8f), 1.15f, "Concrete");
            Crate(solid, art, new Vector3(4.75f, 0, -1.75f), 1.25f, "Olive");
            Crate(solid, art, new Vector3(-13.5f, 0, -16), 1.85f, "Cargo");
            for (int i = 0; i < 3; i++)
            {
                float x = 5.3f + i * 2.85f;
                Box("Road barrier", solid, new Vector3(x, .47f, -17.6f), new Vector3(2.6f, .94f, .68f), "Concrete");
                Box("Barrier reflector", art, new Vector3(x, .73f, -17.97f), new Vector3(2.36f, .085f, .04f), "Amber", false);
            }

            PointLight(art, new Vector3(3, 4.5f, 26), "#FFE4B3", 19, 15);
        }

        static void Container(Transform solid, Transform art, Vector3 pos, Vector3 size, string material, string name)
        {
            Box(name, solid, pos + Vector3.up * (size.y / 2), size, material);
            for (float z = -size.z / 2 + .32f; z < size.z / 2; z += .51f)
            {
                for (int side = -1; side <= 1; side += 2)
                    Box("Corrugation", art, pos + new Vector3(side * (size.x / 2 + .045f), size.y / 2, z),
                        new Vector3(.09f, size.y - .27f, .11f), material, false);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Door frame", art, pos + new Vector3(side * (size.x / 2 - .19f), size.y / 2, -size.z / 2 - .035f),
                    new Vector3(.14f, size.y, .11f), "Black", false);
                Box("Door latch", art, pos + new Vector3(side * .61f, size.y / 2, -size.z / 2 - .063f),
                    new Vector3(.078f, size.y - .49f, .095f), "Steel", false);
            }

            Box("ID plate", art, pos + new Vector3(0, size.y * .76f, -size.z / 2 - .055f), new Vector3(2.7f, .42f, .086f), "Black", false);
            Sign(name, art, pos + new Vector3(0, size.y * .76f, -size.z / 2 - .11f), .043f, "#E8DCC3");
        }

        static void Crate(Transform solid, Transform art, Vector3 pos, float size, string paint)
        {
            Box("Field crate", solid, pos + Vector3.up * size * .5f, new Vector3(size, size, size), paint);
            for (int i = -1; i <= 1; i += 2)
            {
                Box("Horizontal band", art, pos + new Vector3(0, size * (.5f + i * .33f), 0),
                    new Vector3(size + .08f, .083f, size + .08f), "Black", false);
                Box("Corner strip", art, pos + new Vector3(size * i * .39f, size * .5f, -size * .5f - .018f),
                    new Vector3(.09f, size, .044f), "Steel", false);
            }
            Box("Case stencil", art, pos + new Vector3(0, size * .55f, -size * .5f - .02f),
                new Vector3(size * .31f, .075f, .052f), "Amber", false);
        }

        static void CreateExtraction(Transform solid, Transform art, Transform marker,
            out GameObject locked, out GameObject ready)
        {
            Vector3 p = marker.position;
            Box("Extraction deck", art, p + new Vector3(0, .018f, 0), new Vector3(3.8f, .029f, 3.5f), "Metal", false);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Gate pillar", solid, p + new Vector3(side * 2, 1.65f, 1.4f), new Vector3(.42f, 3.3f, .42f), "Black");
                Box("Gate pillar trim", art, p + new Vector3(side * 2, 1.66f, 1.16f), new Vector3(.149f, 2.6f, .07f), "Steel", false);
                Box("Landing marking", art, p + new Vector3(side * 1.7f, .049f, 0), new Vector3(.115f, .018f, 3.25f), "Mint", false);
            }

            Box("Gate header", art, p + new Vector3(0, 3.14f, 1.4f), new Vector3(3.8f, .46f, .42f), "Black", false);
            Sign("E X T R A C T I O N", art, p + new Vector3(0, 3.14f, 1.145f), .06f, "#B2FFD9");
            locked = Box("Secured beacon", art, p + new Vector3(0, 3.49f, 1.4f), new Vector3(.94f, .17f, .23f), "Red", false);
            ready = Box("Active beacon", art, p + new Vector3(0, 3.49f, 1.4f), new Vector3(.94f, .17f, .23f), "Mint", false);
            ready.SetActive(false);
        }

        static void PointLight(Transform parent, Vector3 pos, string color, float intensity, float range)
        {
            var lamp = Node("Practical light", parent, pos).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.color = Shade(color);
            lamp.shadows = LightShadows.None;
        }
    }
}
