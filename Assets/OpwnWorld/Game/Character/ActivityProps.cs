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
        Transform[] wheels;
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
                case CharacterPose.Cycle:
                case CharacterPose.Propose: case CharacterPose.Cradle: case CharacterPose.Petition:
                case CharacterPose.Scan:
                case CharacterPose.Photograph:
                case CharacterPose.Prune:
                case CharacterPose.Roller:
                case CharacterPose.Trim:
                case CharacterPose.Pour:
                case CharacterPose.Report:
                case CharacterPose.Examine:
                case CharacterPose.Adjust:
                case CharacterPose.Measure:
                case CharacterPose.Stamp:
                case CharacterPose.TestTube:
                case CharacterPose.Brush:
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
            bool anchored = pose == CharacterPose.Cycle || pose == CharacterPose.Cradle || ball || pose == CharacterPose.Guitar || pose == CharacterPose.Drive;
            bool onLeft = pose == CharacterPose.Read || pose == CharacterPose.Write || pose == CharacterPose.Clinic;
            root = Prims.Empty(anchored ? visual : onLeft ? left : right, "Prop_" + pose,
                anchored ? Vector3.zero : new Vector3(0,-b.foreArm - b.hand * .44f,.02f * scale)).transform;
            root.localScale = Vector3.one * scale;
            const string paper = "#FFF2D5", dark = "#263643", wood = "#A86940", mint = "#32A697";
            switch (pose)
            {
                case CharacterPose.Cycle:
                    wheels=new Transform[2];
                    for(int i=0;i<2;i++)
                    {
                        var hub=wheels[i]=Prims.Empty(root,"Roda",new Vector3(0,.33f,i==0?-.46f:.65f)).transform;
                        for(int k=0;k<20;k++)
                        {
                            float a=k*Mathf.PI*.1f;
                            var tire=Prims.Cube(hub,"Pneu",new Vector3(0,.322f*Mathf.Cos(a),.322f*Mathf.Sin(a)),
                                new Vector3(.046f,.035f,.107f),Dye(dark));
                            tire.transform.localRotation=Quaternion.Euler(k*18,0,0);
                        }
                        for(int k=0;k<5;k++)
                            Prims.Cube(hub,"Raio",Vector3.zero,new Vector3(.012f,.63f,.012f),Dye(paper))
                                .transform.localRotation=Quaternion.Euler(k*36,0,0);
                    }
                    Box(root,"Quadro",new Vector3(0,.34f,.1f),new Vector3(.041f,.042f,1.12f),mint);
                    Box(root,"Canote",new Vector3(0,.54f,0),new Vector3(.042f,.43f,.04f),mint);
                    Box(root,"Selim",new Vector3(0,.74f,0),new Vector3(.16f,.055f,.24f),dark);
                    Box(root,"Garfo",new Vector3(0,.71f,.65f),new Vector3(.038f,.81f,.038f),mint);
                    Box(root,"Guidão",new Vector3(0,1.115f,.65f),new Vector3(.53f,.038f,.04f),dark);
                    break;
                case CharacterPose.Petition:
                    Box(root,"Panfleto",Vector3.zero,new Vector3(.14f,.19f,.008f),paper);
                    Box(root,"Faixa",new Vector3(0,.04f,.006f),new Vector3(.14f,.045f,.006f),mint);
                    break;
                case CharacterPose.Propose:
                    Box(root,"Estojo",Vector3.zero,new Vector3(.09f,.045f,.08f),dark);
                    Box(root,"Tampa",new Vector3(0,.045f,-.038f),new Vector3(.09f,.075f,.014f),dark);
                    Prims.Ball(root,"Aliança",new Vector3(0,.035f,0),Vector3.one*.032f,Dye("#FFD15C"));
                    break;
                case CharacterPose.Cradle:
                    Prims.Ball(root,"Manta",Vector3.zero,new Vector3(.48f,.21f,.22f),Dye(mint));
                    Prims.Ball(root,"Gorro",new Vector3(-.17f,.06f,0),Vector3.one*.205f,Dye(paper));
                    Prims.Ball(root,"Rosto",new Vector3(-.16f,.10f,.045f),Vector3.one*.161f,Dye("#BC7B57"));
                    for(int i=-1;i<=1;i+=2)
                        Box(root,"Olhos",new Vector3(-.16f+i*.031f,.144f,.107f),new Vector3(.019f,.006f,.008f),dark);
                    Tick(0);
                    break;
                case CharacterPose.Scan:
                    Box(root,"Leitor",new Vector3(0,0,0f),new Vector3(.07f,.08f,.16f),dark);
                    Box(root,"Laser",new Vector3(0,0,0.16f),new Vector3(.055f,.016f,.01f),"#FF4040");
                    break;
                case CharacterPose.Photograph:
                    Box(root,"Câmera",new Vector3(0,0,0f),new Vector3(.21f,.135f,.09f),dark);
                    Box(root,"Lente",new Vector3(0,0,0.09f),new Vector3(.09f,.09f,.11f),mint);
                    break;
                case CharacterPose.Prune:
                    Box(root,"Pá",new Vector3(0,0,0f),new Vector3(.04f,.04f,.32f),wood);
                    Box(root,"Ponta",new Vector3(0,0,0.32f),new Vector3(.12f,.02f,.14f),dark);
                    break;
                case CharacterPose.Roller:
                    Box(root,"Haste",new Vector3(0,0,0f),new Vector3(.025f,.025f,.48f),wood);
                    Box(root,"Rolo",new Vector3(0,0,0.48f),new Vector3(.32f,.09f,.09f),mint);
                    break;
                case CharacterPose.Trim:
                    Box(root,"Pente",new Vector3(0,0,0f),new Vector3(.03f,.055f,.18f),dark);
                    Box(root,"Dentes",new Vector3(0,0,0.18f),new Vector3(.025f,.08f,.09f),paper);
                    break;
                case CharacterPose.Pour:
                    Box(root,"Jarra",new Vector3(0,0,0f),new Vector3(.115f,.19f,.12f),mint);
                    Box(root,"Bico",new Vector3(0,0,0.12f),new Vector3(.08f,.08f,.06f),paper);
                    break;
                case CharacterPose.Report:
                    Box(root,"Microfone",new Vector3(0,0,0f),new Vector3(.045f,.045f,.18f),dark);
                    Box(root,"Espuma",new Vector3(0,0,0.18f),new Vector3(.09f,.09f,.09f),mint);
                    break;
                case CharacterPose.Examine:
                    Box(root,"Sensor",new Vector3(0,0,0f),new Vector3(.04f,.04f,.13f),dark);
                    Box(root,"Sonda",new Vector3(0,0,0.13f),new Vector3(.066f,.066f,.035f),mint);
                    break;
                case CharacterPose.Adjust:
                    Box(root,"Chave",new Vector3(0,0,0f),new Vector3(.046f,.022f,.26f),dark);
                    Box(root,"Ajuste",new Vector3(0,0,0.26f),new Vector3(.085f,.03f,.063f),paper);
                    break;
                case CharacterPose.Measure:
                    Box(root,"Trena",new Vector3(0,0,0f),new Vector3(.09f,.09f,.06f),wood);
                    Box(root,"Fita",new Vector3(0,0,0.06f),new Vector3(.02f,.012f,.31f),"#FFC344");
                    break;
                case CharacterPose.Stamp:
                    Box(root,"Carimbo",new Vector3(0,0,0f),new Vector3(.052f,.052f,.11f),wood);
                    Box(root,"Base",new Vector3(0,0,0.11f),new Vector3(.09f,.09f,.038f),dark);
                    break;
                case CharacterPose.TestTube:
                    Box(root,"Amostra",new Vector3(0,0,0f),new Vector3(.038f,.038f,.15f),mint);
                    Box(root,"Tampa",new Vector3(0,0,0.15f),new Vector3(.046f,.046f,.026f),paper);
                    break;
                case CharacterPose.Brush:
                    Box(root,"Escova",new Vector3(0,0,0f),new Vector3(.014f,.016f,.17f),mint);
                    Box(root,"Cerdas",new Vector3(0,0,0.17f),new Vector3(.02f,.03f,.04f),paper);
                    break;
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
            if (wheels!=null)
            {
                foreach(var wheel in wheels) wheel.localRotation=Quaternion.Euler(t*340,0,0);
                return;
            }
            if (kind == CharacterPose.Cradle)
            {
                root.localPosition=new Vector3(.054f*Mathf.Sin(4*t),1.14f+.018f*Mathf.Cos(4*t),.30f)*scale;
                root.localRotation=Quaternion.Euler(0,0,-12+6*Mathf.Sin(4*t));
                return;
            }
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
                    float travel = phase<1 ? 0 : Mathf.Sin((phase-1)*Mathf.PI);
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
