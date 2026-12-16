using UnityEngine;

namespace OpwnWorld.Game
{
    // Local coordinates follow the forearm bone. Loose objects use the actor's facing frame.
    internal sealed class ActivityProps
    {
        readonly Transform root;
        readonly CharacterPose kind;
        readonly float scale;
        Transform moving;
        static Color Dye(string hex) => MaterialCache.Hex(hex);
        static void Box(Transform parent, string name, Vector3 p, Vector3 size, string color, float roll = 0)
        {
            var part = Prims.Cube(parent, name, p, size, Dye(color));
            part.transform.localRotation = Quaternion.Euler(0,0,roll);
        }

        public static ActivityProps Create(CharacterPose pose, BodySpec b, Transform visual, Transform left, Transform right)
        {
            switch (pose)
            {
                case CharacterPose.Read: case CharacterPose.Write: case CharacterPose.Clinic:
                case CharacterPose.Phone: case CharacterPose.Cook: case CharacterPose.Sweep:
                case CharacterPose.Drink: case CharacterPose.Eat: case CharacterPose.Fix:
                case CharacterPose.Kick: case CharacterPose.Bounce: case CharacterPose.Volley:
                case CharacterPose.Guitar: case CharacterPose.Fold: case CharacterPose.Carry:
                case CharacterPose.Serve: case CharacterPose.Play: case CharacterPose.Reach:
                case CharacterPose.Wash: case CharacterPose.Tidy: case CharacterPose.Drive:
                    return new ActivityProps(pose,b,visual,left,right);
                default: return null;
            }
        }

        ActivityProps(CharacterPose pose, BodySpec b, Transform visual, Transform left, Transform right)
        {
            kind = pose;
            scale = b.height / 1.8f;
            bool ball = pose == CharacterPose.Kick || pose == CharacterPose.Bounce || pose == CharacterPose.Volley;
            bool anchored = ball || pose == CharacterPose.Guitar || pose == CharacterPose.Drive;
            bool onLeft = pose == CharacterPose.Read || pose == CharacterPose.Write || pose == CharacterPose.Clinic;
            root = Prims.Empty(anchored ? visual : onLeft ? left : right, "Prop_" + pose,
                anchored ? Vector3.zero : new Vector3(0,-b.foreArm - b.hand * .44f,.02f * scale)).transform;
            root.localScale = Vector3.one * scale;
            const string paper = "#FFF2D5", dark = "#263643", wood = "#A86940", mint = "#32A697";
            switch (pose)
            {
                case CharacterPose.Read: case CharacterPose.Write: case CharacterPose.Clinic:
                    Box(root,"Capa",new Vector3(.094f,0,0),new Vector3(.31f,.022f,.226f),mint);
                    Box(root,"Folhas",new Vector3(.094f,.02f,0),new Vector3(.296f,.024f,.21f),paper);
                    for (int i=0;i<5;i++)
                        Box(root,"Linha",new Vector3(.094f,.033f,.067f-i*.03f),new Vector3(.22f,.003f,.005f),dark);
                    break;
                case CharacterPose.Phone:
                    Box(root,"Celular",Vector3.zero,new Vector3(.094f,.17f,.019f),dark);
                    Box(root,"Tela",new Vector3(0,0,-.011f),new Vector3(.078f,.14f,.006f),"#77DAE9");
                    break;
                case CharacterPose.Eat: case CharacterPose.Cook: case CharacterPose.Fix:
                    bool tool = pose == CharacterPose.Fix;
                    float len = pose == CharacterPose.Eat ? .16f : .32f;
                    Box(root,"Cabo",new Vector3(0,0,.03f),new Vector3(.022f,.022f,len),wood);
                    if (tool) Box(root,"Cabeça",new Vector3(0,0,.19f),new Vector3(.17f,.055f,.054f),dark);
                    else Prims.Ball(root,"Colher",new Vector3(0,0,len*.5f+.03f),new Vector3(.052f,.016f,.078f),Dye(paper));
                    break;
                case CharacterPose.Drink:
                    Prims.Cylinder(root,"Copo",Vector3.zero,.098f,.15f,Dye(mint));
                    Prims.Cylinder(root,"Café",new Vector3(0,.076f,0),.09f,.005f,Dye("#593321"));
                    break;
                case CharacterPose.Sweep:
                    Box(root,"Cabo",new Vector3(0,-.3f,0),new Vector3(.025f,1.44f,.025f),wood);
                    Box(root,"Escova",new Vector3(0,-1.02f,0),new Vector3(.36f,.086f,.11f),mint);
                    Box(root,"Cerdas",new Vector3(0,-1.095f,0),new Vector3(.34f,.07f,.09f),dark);
                    break;
                case CharacterPose.Kick: case CharacterPose.Bounce: case CharacterPose.Volley:
                    moving = Prims.Empty(root,"Bola",Vector3.zero).transform;
                    Prims.Ball(moving,"Couro",Vector3.zero,Vector3.one*.23f,Dye(pose == CharacterPose.Bounce ? "#E67030" : paper));
                    for (int i=0;i<6;i++)
                    {
                        var patch = Prims.Cylinder(moving,"Gomo",Vector3.zero,.085f,.006f,Dye(pose == CharacterPose.Volley ? "#2484BD" : dark),false,6);
                        patch.transform.localRotation = Quaternion.Euler(i < 4 ? 90 : i == 4 ? 0 : 180, i*90,0);
                        patch.transform.localPosition = patch.transform.localRotation * Vector3.up * .111f;
                    }
                    break;
                case CharacterPose.Drive:
                    Box(root,"Banco",new Vector3(0,.41f,0),new Vector3(.51f,.115f,.50f),dark);
                    Box(root,"Encosto",new Vector3(0,.78f,-.26f),new Vector3(.52f,.76f,.106f),dark);
                    Box(root,"Painel",new Vector3(0,.87f,.68f),new Vector3(1.12f,.19f,.21f),dark);
                    moving = Prims.Empty(root,"Volante",new Vector3(0,.96f,.49f)).transform;
                    for (int i=0;i<12;i++)
                    {
                        float a = i * Mathf.PI/6;
                        Box(moving,"Aro",new Vector3(.18f*Mathf.Cos(a),.18f*Mathf.Sin(a),0),
                            new Vector3(.029f,.101f,.03f),"#444652",i*30);
                    }
                    Box(moving,"Eixo",Vector3.zero,new Vector3(.36f,.037f,.032f),dark);
                    break;
                case CharacterPose.Guitar:
                    root.localPosition = new Vector3(.06f,1.08f,.24f)*scale;
                    root.localRotation = Quaternion.Euler(0,0,-26);
                    Prims.Ball(root,"Corpo",Vector3.zero,new Vector3(.47f,.39f,.13f),Dye(wood));
                    Box(root,"Braço",new Vector3(-.41f,0,0),new Vector3(.64f,.073f,.056f),dark);
                    Prims.Ball(root,"Boca",new Vector3(0,0,.062f),new Vector3(.14f,.14f,.014f),Dye(dark));
                    for(int i=-1;i<2;i++) Box(root,"Corda",new Vector3(-.28f,i*.014f,.075f),new Vector3(.8f,.004f,.003f),paper);
                    break;
                case CharacterPose.Serve:
                    Prims.Cylinder(root,"Prato",new Vector3(-.13f,0,0),.34f,.022f,Dye(paper));
                    Prims.Ball(root,"Refeição",new Vector3(-.13f,.03f,0),new Vector3(.23f,.07f,.21f),Dye("#D88836"));
                    break;
                case CharacterPose.Wash: case CharacterPose.Tidy: case CharacterPose.Play:
                    Box(root,"Peça",Vector3.zero,new Vector3(.12f,.065f,.086f),pose == CharacterPose.Play ? "#F66E42" : mint);
                    break;
                default:
                    Box(root,"Volume",new Vector3(-.14f,.058f,0),new Vector3(.36f,pose == CharacterPose.Fold ? .07f : .2f,.23f),
                        pose == CharacterPose.Fold ? mint : "#CEA170");
                    Box(root,"Faixa",new Vector3(-.14f,.058f,0),new Vector3(.045f,pose == CharacterPose.Fold ? .075f : .205f,.235f),paper);
                    break;
            }
            Tick(0);
        }

        public void Tick(float t)
        {
            if (kind == CharacterPose.Drive)
            {
                moving.localRotation = Quaternion.Euler(-25,0,30*Mathf.Sin(t*4));
                return;
            }
            if (moving != null)
            {
                float phase = t % 2;
                if (kind == CharacterPose.Kick)
                {
                    float travel = Mathf.Sin(phase * Mathf.PI * .5f);
                    moving.localPosition = new Vector3(.14f,.12f+.22f*travel,.32f+1.38f*travel);
                    moving.localRotation = Quaternion.Euler(720*travel,0,0);
                }
                else
                {
                    float u = kind == CharacterPose.Volley ? t % 1.55f / 1.55f : t % (Mathf.PI*.5f) / (Mathf.PI*.5f);
                    moving.localPosition = kind == CharacterPose.Volley
                        ? new Vector3(0,1.94f+4.1f*u*(1-u),.35f)
                        : new Vector3(.41f,.12f+3.04f*u*(1-u),.40f);
                    moving.localRotation = Quaternion.Euler(270*t,0,0);
                }
            }
            if (kind == CharacterPose.Guitar) root.localRotation = Quaternion.Euler(0,0,-26+3*Mathf.Sin(4*t));
            if (kind == CharacterPose.Sweep || kind == CharacterPose.Drink || kind == CharacterPose.Serve ||
                kind == CharacterPose.Carry || kind == CharacterPose.Fold || kind == CharacterPose.Read ||
                kind == CharacterPose.Write || kind == CharacterPose.Clinic)
            {
                float tilt = kind == CharacterPose.Drink ? 26*(1-Mathf.Cos(4*t)) : kind == CharacterPose.Read ? -34 : 0;
                root.rotation = Quaternion.Euler(tilt,root.parent.eulerAngles.y,0);
            }
        }

        public void Release()
        {
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }
    }
}
