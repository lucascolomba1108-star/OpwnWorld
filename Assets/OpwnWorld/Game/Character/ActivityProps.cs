using UnityEngine;

namespace OpwnWorld.Game
{
    // Local coordinates follow the wrist. Loose objects use the actor's facing frame.
    internal sealed partial class ActivityProps
    {
        readonly Transform root;
        readonly CharacterPose kind;
        readonly float scale;
        Transform moving;
        Transform[] wheels,sticks,keys;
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
                case CharacterPose.Sled: case CharacterPose.Ride: case CharacterPose.Surf: case CharacterPose.Snowshoe: case CharacterPose.Refuel: case CharacterPose.Stitch: case CharacterPose.Paint: case CharacterPose.FreeThrow:
                case CharacterPose.Fish: case CharacterPose.Ski: case CharacterPose.Hockey:
                case CharacterPose.Piano: case CharacterPose.Drums: case CharacterPose.Sing:
                case CharacterPose.WorkAtDesk:
                case CharacterPose.Cycle:
                case CharacterPose.Propose: case CharacterPose.Cradle: case CharacterPose.Petition:
                case CharacterPose.Scan:
                case CharacterPose.Photograph:
                case CharacterPose.Prune:
                case CharacterPose.Roller:
                case CharacterPose.Trim:
                case CharacterPose.Sow: case CharacterPose.Feed: case CharacterPose.Curd: case CharacterPose.Reap: case CharacterPose.Bag: case CharacterPose.Haul:
                case CharacterPose.Water: case CharacterPose.Pour:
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
                case CharacterPose.Serve: case CharacterPose.Play:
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
            bool anchored = IsOutdoorTask(pose) || IsFieldTask(pose) || pose==CharacterPose.Water || pose==CharacterPose.Fish || pose==CharacterPose.Ski || pose==CharacterPose.Hockey ||
                pose==CharacterPose.Piano || pose==CharacterPose.Sing || pose==CharacterPose.Drums || pose==CharacterPose.Photograph || pose==CharacterPose.Drink || pose==CharacterPose.WorkAtDesk || pose==CharacterPose.Phone || pose==CharacterPose.Carry || pose==CharacterPose.Fold ||
                pose==CharacterPose.Serve || pose==CharacterPose.Sweep || pose==CharacterPose.Read ||
                pose==CharacterPose.Write || pose==CharacterPose.Clinic || pose == CharacterPose.Cycle || pose == CharacterPose.Cradle || ball || pose == CharacterPose.Guitar || pose == CharacterPose.Drive;
            root = Prims.Empty(anchored ? visual : right, "Prop_" + pose,
                anchored ? Vector3.zero : new Vector3(-b.handW*.79f,-b.hand*.53f,0)).transform;
            root.localScale = Vector3.one * scale;
            const string paper = "#FFF2D5", dark = "#263643", wood = "#A86940", mint = "#32A697";
            switch (pose)
            {
                case CharacterPose.Sled: case CharacterPose.Ride: case CharacterPose.Surf: case CharacterPose.Snowshoe: case CharacterPose.Refuel: case CharacterPose.Stitch: case CharacterPose.Paint: case CharacterPose.FreeThrow:
                    BuildOutdoorTask(); break;
                case CharacterPose.Fish:
                    Box(root,"Cabo",Vector3.zero,new Vector3(.033f,.46f,.033f),wood);
                    Box(root,"Vara",Vector3.up*.76f,new Vector3(.012f,1.08f,.012f),dark);
                    Prims.Cylinder(root,"Carretilha",new Vector3(0,0,-.05f),.09f,.055f,Dye(mint)).transform.localRotation=Quaternion.Euler(0,0,90);
                    break;
                case CharacterPose.Hockey:
                    Box(root,"Taco",Vector3.down*.48f,new Vector3(.034f,1.43f,.027f),dark);
                    Box(root,"Lâmina",new Vector3(.115f,-1.17f,0),new Vector3(.26f,.065f,.021f),wood);
                    break;
                case CharacterPose.Ski:
                    sticks=new Transform[2];
                    for(int i=0;i<2;i++)
                    {
                        Box(root,"Esqui",new Vector3((2*i-1)*.15f,.012f,.14f),new Vector3(.128f,.023f,1.57f),dark);
                        Box(root,"Ponta",new Vector3((2*i-1)*.15f,.017f,.89f),new Vector3(.129f,.026f,.09f),mint);
                        sticks[i]=Prims.Empty(root,"Bastão",Vector3.zero).transform;
                        Box(sticks[i],"Cabo",Vector3.zero,new Vector3(.034f,.19f,.034f),dark);
                        Box(sticks[i],"Haste",Vector3.down*.60f,new Vector3(.016f,1.04f,.016f),mint);
                        Prims.Cylinder(sticks[i],"Cesta",Vector3.down*1.05f,.08f,.013f,Dye(dark));
                    }
                    break;
                case CharacterPose.WorkAtDesk:
                    Box(root,"Keyboard",Vector3.zero,new Vector3(.46f,.023f,.18f),dark);
                    for(int r=0;r<4;r++)
                        Box(root,"Keys",new Vector3(0,.015f,.059f-r*.039f),new Vector3(.43f,.012f,.032f),paper);
                    for(int k=-5;k<=5;k++)
                        Box(root,"Gap",new Vector3(.036f*k,.021f,0),new Vector3(.004f,.003f,.156f),dark);
                    break;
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
                    Box(root,"Ponta",new Vector3(0,0,.20f),new Vector3(.12f,.02f,.14f),dark);
                    break;
                case CharacterPose.Roller:
                    root.localRotation=Quaternion.Euler(54,0,0);
                    Box(root,"Cabo",new Vector3(0,0,.024f),new Vector3(.04f,.04f,.24f),wood);
                    Box(root,"Haste",new Vector3(0,0,.214f),new Vector3(.016f,.016f,.156f),dark);
                    Box(root,"Suporte",new Vector3(.078f,0,.29f),new Vector3(.172f,.016f,.016f),dark);
                    Box(root,"Eixo",new Vector3(.156f,0,.35f),new Vector3(.016f,.016f,.14f),dark);
                    Prims.Cylinder(root,"Rolo",new Vector3(0,0,.412f),.096f,.31f,Dye(mint))
                        .transform.localRotation=Quaternion.Euler(0,0,90);
                    break;
                case CharacterPose.Trim:
                    Box(root,"Pente",new Vector3(0,0,0f),new Vector3(.03f,.055f,.18f),dark);
                    Box(root,"Dentes",new Vector3(0,0,.105f),new Vector3(.025f,.08f,.09f),paper);
                    break;
                case CharacterPose.Sow: case CharacterPose.Feed: case CharacterPose.Curd: case CharacterPose.Reap: case CharacterPose.Bag: case CharacterPose.Haul:
                    BuildFieldTools(); break;
                case CharacterPose.Water:
                    Prims.Cylinder(root,"Regador",Vector3.down*.19f,.232f,.21f,Dye(mint),false,18);
                    foreach(float y in new[]{-.285f,-.09f})
                        Prims.Cylinder(root,"Aro",Vector3.up*y,.244f,.014f,Dye(dark),false,18);
                    Prims.Cylinder(root,"Boca",Vector3.down*.082f,.16f,.012f,Dye(dark));
                    foreach(int side in new[]{-1,1})
                        Box(root,"Alça",new Vector3(0,-.04f,side*.092f),new Vector3(.023f,.114f,.023f),dark);
                    Prims.Cylinder(root,"Empunhadura",Vector3.zero,.034f,.202f,Dye(wood)).transform.localRotation=Quaternion.Euler(90,0,0);
                    Prims.Cylinder(root,"Tubo do regador",new Vector3(0,-.17f,.211f),.042f,.32f,Dye(mint)).transform.localRotation=Quaternion.Euler(57,0,0);
                    Prims.Cylinder(root,"Crivo",new Vector3(0,-.08f,.35f),.083f,.042f,Dye(dark)).transform.localRotation=Quaternion.Euler(57,0,0);
                    sticks=new Transform[6];
                    for(int i=0;i<sticks.Length;i++)
                        sticks[i]=Prims.Cylinder(root,"Água",Vector3.zero,.009f,.12f,Dye("#73C4DB"),false,6).transform;
                    break;
                case CharacterPose.Pour:
                    Box(root,"Jarra",new Vector3(0,0,0f),new Vector3(.115f,.19f,.12f),mint);
                    Box(root,"Spout",new Vector3(0,0,.086f),new Vector3(.08f,.08f,.06f),paper);
                    break;
                case CharacterPose.Report:
                    Box(root,"Microfone",new Vector3(0,0,0f),new Vector3(.045f,.045f,.18f),dark);
                    Box(root,"Espuma",new Vector3(0,0,.115f),new Vector3(.09f,.09f,.09f),mint);
                    break;
                case CharacterPose.Examine:
                    Box(root,"Sensor",new Vector3(0,0,0f),new Vector3(.04f,.04f,.13f),dark);
                    Box(root,"Sonda",new Vector3(0,0,.077f),new Vector3(.066f,.066f,.035f),mint);
                    break;
                case CharacterPose.Adjust:
                    Box(root,"Chave",new Vector3(0,0,0f),new Vector3(.046f,.022f,.26f),dark);
                    Box(root,"Ajuste",new Vector3(0,0,.154f),new Vector3(.085f,.03f,.063f),paper);
                    break;
                case CharacterPose.Measure:
                    Box(root,"Trena",new Vector3(0,0,0f),new Vector3(.09f,.09f,.06f),wood);
                    Box(root,"Fita",new Vector3(0,0,0.06f),new Vector3(.02f,.012f,.31f),"#FFC344");
                    break;
                case CharacterPose.Stamp:
                    Box(root,"Carimbo",new Vector3(0,0,0f),new Vector3(.052f,.052f,.11f),wood);
                    Box(root,"Base",new Vector3(0,0,.069f),new Vector3(.09f,.09f,.038f),dark);
                    break;
                case CharacterPose.TestTube:
                    Box(root,"Amostra",new Vector3(0,0,0f),new Vector3(.038f,.038f,.15f),mint);
                    Box(root,"Tampa",new Vector3(0,0,.084f),new Vector3(.046f,.046f,.026f),paper);
                    break;
                case CharacterPose.Brush:
                    Box(root,"Escova",new Vector3(0,0,0f),new Vector3(.014f,.016f,.17f),mint);
                    Box(root,"Cerdas",new Vector3(0,0,.10f),new Vector3(.02f,.03f,.04f),paper);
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
                case CharacterPose.Sing:
                    Prims.Cylinder(root,"Mic",new Vector3(0,-.104f,0),.042f,.215f,Dye(dark));
                    Prims.Ball(root,"Grade",Vector3.zero,new Vector3(.074f,.088f,.074f),Dye("#696F88"));
                    Prims.Cylinder(root,"Anel",new Vector3(0,-.048f,0),.046f,.018f,Dye(mint));
                    break;
                case CharacterPose.Piano:
                    Box(root,"Piano",new Vector3(0,-.048f,.04f),new Vector3(.89f,.076f,.26f),dark);
                    keys=new Transform[21];
                    for(int i=0;i<keys.Length;i++)
                    {
                        float x=(i-10)*.039f;
                        keys[i]=Prims.Cube(root,"Tecla",new Vector3(x,0,0),new Vector3(.037f,.022f,.154f),Dye(paper)).transform;
                        if(i%7!=2 && i%7!=6)
                            Box(root,"Sustenido",new Vector3(x+.0195f,.022f,.033f),new Vector3(.024f,.026f,.089f),dark);
                    }
                    for(int i=-1;i<=1;i+=2)
                        Box(root,"Suporte",new Vector3(i*.32f,-.53f,.05f),new Vector3(.032f,.95f,.048f),dark);
                    break;
                case CharacterPose.Drums:
                    sticks=new Transform[2];
                    for(int i=0;i<2;i++)
                    {
                        float x=(2*i-1)*.187f;
                        Prims.Cylinder(root,"Tambor",new Vector3(x,-.11f,0),.342f,.21f,Dye("#973844"));
                        Prims.Cylinder(root,"Pele",new Vector3(x,0,0),.35f,.022f,Dye(paper));
                        Prims.Cylinder(root,"Tripé",new Vector3(x,-.55f,0),.033f,.77f,Dye(dark));
                        float rim=x*2.35f;
                        Prims.Cylinder(root,"Haste",new Vector3(rim,-.36f,.13f),.019f,1.14f,Dye(dark));
                        Prims.Cylinder(root,"Prato",new Vector3(rim,.21f,.13f),.285f,.012f,Dye("#E2B454"));
                        var stick=sticks[i]=Prims.Empty(root,"Baqueta",Vector3.zero).transform;
                        Box(stick,"Madeira",new Vector3(0,0,.093f),new Vector3(.017f,.017f,.36f),wood);
                        Prims.Ball(stick,"Ponta",new Vector3(0,0,.28f),Vector3.one*.025f,Dye(paper));
                    }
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
            if (wheels!=null && kind==CharacterPose.Cycle)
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
            if (moving != null && !IsFieldTask(kind) && !IsOutdoorTask(kind))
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
                        : new Vector3(.34f,.12f+3.48f*u*(1-u),.34f);
                    moving.localRotation = Quaternion.Euler(270*t,0,0);
                }
            }
            if (kind == CharacterPose.Guitar) root.localRotation = Quaternion.Euler(0,0,-26+3*Mathf.Sin(4*t));

        }

#if OPWN_SCENE_EXPORT
        internal static System.Action<float> MeasureGrip;
#endif
        // Object sockets are expressed in the prop's own space. The elbow bends out and down.
        public void Contact(HandRig left,HandRig right,Transform visual,BodySpec b,float t,bool seated)
        {
            float size=b.height/1.8f;
            float pulse=Mathf.Sin(t*4);
            void Grip(HandRig hand,Transform frame,Vector3 at,Quaternion rotation,float weight=1)
            {
                float side=hand==left?-1:1;
                hand.Reach(frame.TransformPoint(at),frame.rotation*rotation,
                    visual.TransformDirection(new Vector3(side*.65f,-1,-.35f)),weight);
#if OPWN_SCENE_EXPORT
                if(weight>=.99f) MeasureGrip?.Invoke((frame.TransformPoint(at)-hand.Wrist.position).magnitude);
#endif
            }
            var ahead=Quaternion.Euler(-90,0,0);
            var palmL=Quaternion.LookRotation(Vector3.left,Vector3.back);
            var palmR=Quaternion.LookRotation(Vector3.right,Vector3.back);
            switch(kind)
            {
                case CharacterPose.Sled: case CharacterPose.Ride: case CharacterPose.Surf: case CharacterPose.Snowshoe: case CharacterPose.Refuel: case CharacterPose.Stitch: case CharacterPose.Paint: case CharacterPose.FreeThrow:
                    MoveOutdoorTask(t);
                    if(kind==CharacterPose.Surf || kind==CharacterPose.FreeThrow) break;
                    if(kind==CharacterPose.Ride || kind==CharacterPose.Sled || kind==CharacterPose.Snowshoe)
                    {
                        Grip(left,sticks[0],new Vector3(-.046f,0,-.088f),ahead);
                        Grip(right,sticks[1],new Vector3(.046f,0,-.088f),ahead);
                    }
                    else Grip(right,moving,new Vector3(.044f,0,-.082f),ahead);
                    break;
                case CharacterPose.Sow: case CharacterPose.Feed: case CharacterPose.Curd: case CharacterPose.Reap: case CharacterPose.Bag: case CharacterPose.Haul:
                    MoveFieldTools(t);
                    Grip(right,moving,new Vector3(.047f,0,-.09f),ahead);
                    if(kind==CharacterPose.Haul)
                        Grip(left,moving,new Vector3(-.405f,0,-.09f),ahead);
                    break;
                case CharacterPose.Water:
                    float tilt=.5f-.5f*Mathf.Cos(2.6f*t);
                    root.localPosition=new Vector3(.24f+.072f*pulse,1.14f-.065f*tilt,.44f+.068f*tilt)*size;
                    root.localRotation=Quaternion.Euler(48*tilt,11*pulse,0);
                    Grip(right,root,new Vector3(.048f,.009f,-.092f),ahead);
                    for(int i=0;i<sticks.Length;i++)
                    {
                        float fall=Mathf.Repeat(2.8f*t+i/6f,1);
                        var drop=sticks[i];
                        drop.localScale=new Vector3(.009f,.12f,.009f)*Mathf.Clamp01((tilt-.68f)*7);
                        drop.localRotation=Quaternion.Euler(-48*tilt,0,0);
                        drop.localPosition=new Vector3(0,-.08f,.35f)+drop.localRotation*
                            new Vector3(.016f*Mathf.Sin(i*4),-.07f-.61f*fall*fall,.04f+.21f*fall);
                    }
                    break;
                case CharacterPose.Ski:
                    for(int i=0;i<2;i++)
                    {
                        int side=i==0?-1:1;
                        float swing=side*pulse;
                        sticks[i].localPosition=new Vector3(side*.26f,1.14f+.035f*swing,.38f+.085f*swing);
                        sticks[i].localRotation=Quaternion.Euler(17-14*swing,0,side*5);
                        Grip(i==0?left:right,sticks[i],new Vector3(side*.043f,0,-.095f),ahead);
                    }
                    break;
                case CharacterPose.Fish: case CharacterPose.Hockey:
                    bool fishing=kind==CharacterPose.Fish;
                    root.localPosition=(fishing?new Vector3(.035f,1.24f+.05f*pulse,.39f):
                        new Vector3(.115f+.10f*pulse,1.10f,.406f))*size;
                    root.localRotation=fishing?Quaternion.Euler(44+12*Mathf.Sin(2*t),6*pulse,-14):
                        Quaternion.Euler(-21,17*pulse,-14);
                    Grip(right,root,new Vector3(.045f,.115f,-.096f),ahead);
                    Grip(left,root,new Vector3(-.045f,-.124f,-.096f),ahead);
                    break;
                case CharacterPose.Sing:
                    root.localPosition=new Vector3(.035f+.016f*pulse,1.555f+.014f*pulse,.193f)*size;
                    root.localRotation=Quaternion.Euler(-44,0,10);
                    Grip(right,root,new Vector3(.046f,-.108f,-.087f),ahead);
                    break;
                case CharacterPose.Piano:
                    root.localPosition=new Vector3(0,1.0f,.47f)*size;
                    for(int i=0;i<keys.Length;i++)
                    {
                        var p=keys[i].localPosition;
                        p.y=0;
                        keys[i].localPosition=p;
                    }
                    for(int side=-1;side<=1;side+=2)
                    {
                        float x=side*(.153f+.061f*Mathf.Sin(t*3+side));
                        float tap=Mathf.Max(0,Mathf.Sin(t*12+side));
                        int key=Mathf.RoundToInt(x/.039f)+10;
                        var note=keys[key].localPosition;
                        note.y=-.009f*tap;
                        keys[key].localPosition=note;
                        Grip(side<0?left:right,root,new Vector3(x,.112f-.022f*tap,-.13f),side<0?palmR:palmL);
                    }
                    break;
                case CharacterPose.Drums:
                    root.localPosition=new Vector3(0,.935f,.58f)*size;
                    for(int i=0;i<2;i++)
                    {
                        float side=2*i-1;
                        float up=.5f+.5f*side*Mathf.Sin(8*t);
                        var stick=sticks[i];
                        stick.localPosition=new Vector3(side*.187f,.116f+.13f*up,-.25f);
                        stick.localRotation=Quaternion.Euler(19-48*up,0,0);
                        Grip(i==0?left:right,stick,new Vector3(.034f*side,0,-.084f),ahead);
                    }
                    break;
                case CharacterPose.Photograph:
                    root.localPosition=new Vector3(.018f*pulse,1.53f+.018f*pulse,.322f)*size;
                    root.localRotation=Quaternion.Euler(2*pulse,9*Mathf.Sin(1.5f*t),0);
                    Grip(left,root,new Vector3(-.092f,-.043f,-.11f),palmL);
                    Grip(right,root,new Vector3(.123f,-.025f,-.094f),ahead);
                    break;
                case CharacterPose.Drink:
                    float sip=Mathf.SmoothStep(0,1,.5f-.55f*Mathf.Cos(3*t));
                    root.localPosition=Vector3.Lerp(new Vector3(.20f,1.13f,.36f),new Vector3(.012f,1.485f,.18f),sip)*size;
                    root.localRotation=Quaternion.Euler(-39*sip,0,0);
                    Grip(right,root,new Vector3(.08f,-.014f,-.082f),ahead);
                    break;
                case CharacterPose.WorkAtDesk:
                    root.localPosition=new Vector3(0,seated?.72f:1.0f,seated?.37f:.46f)*size;
                    Grip(left,root,new Vector3(-.106f+.016f*pulse,.092f+.005f*Mathf.Sin(13*t),-.13f),
                        Quaternion.Euler(0,9,0)*palmR);
                    Grip(right,root,new Vector3(.106f+.016f*Mathf.Cos(4*t),.092f+.005f*Mathf.Sin(11*t),-.13f),
                        Quaternion.Euler(0,-9,0)*palmL);
                    break;
                case CharacterPose.Phone:
                {
                    root.localPosition=new Vector3(.065f+.012f*pulse,1.31f+.012f*Mathf.Sin(t*2),.395f)*size;
                    root.localRotation=Quaternion.Euler(24+3*pulse,-5,-4);
                    Grip(right,root,new Vector3(.077f,-.047f,.037f),Quaternion.LookRotation(Vector3.up,Vector3.right));
                    float tap=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*7)),3);
                    var pointing=Quaternion.Euler(-80,22,0);
                    var point=new Vector3(-.021f+.009f*pulse,.023f*Mathf.Sin(t*3),-.038f+.024f*tap);
                    var tip=left.Wrist.InverseTransformPoint(left.IndexTip(b));
                    Grip(left,root,point-pointing*tip/size,pointing);
                    break;
                }
                case CharacterPose.Drive:
                    Grip(left,moving,new Vector3(-.205f,.047f,-.108f),ahead);
                    Grip(right,moving,new Vector3(.205f,.047f,-.108f),ahead);
                    break;
                case CharacterPose.Cycle:
                    Grip(left,root,new Vector3(-.22f,1.16f,.54f),Quaternion.Euler(15,0,0)*palmR);
                    Grip(right,root,new Vector3(.22f,1.16f,.54f),Quaternion.Euler(15,0,0)*palmL);
                    break;
                case CharacterPose.Cradle:
                    Grip(left,root,new Vector3(-.155f,-.117f,-.094f),Quaternion.Euler(0,12,0)*palmL);
                    Grip(right,root,new Vector3(.133f,-.116f,-.094f),Quaternion.Euler(0,-12,0)*palmR);
                    break;
                case CharacterPose.Guitar:
                    Grip(left,root,new Vector3(-.48f,-.065f,.05f),Quaternion.Euler(-150,0,8));
                    Grip(right,root,new Vector3(.068f,.115f+.072f*Mathf.Sin(t*9),.106f),Quaternion.Euler(5,0,-22));
                    break;
                case CharacterPose.Carry: case CharacterPose.Fold: case CharacterPose.Serve:
                    root.localPosition=new Vector3(.14f,1.01f+.026f*pulse,.38f)*size;
                    root.localRotation=Quaternion.Euler(kind==CharacterPose.Fold?9*pulse:0,5*pulse,0);
                    float y=kind==CharacterPose.Fold?-.004f:kind==CharacterPose.Serve?-.034f:-.069f;
                    Grip(left,root,new Vector3(-.27f,y,-.095f),Quaternion.Euler(0,14,0)*palmL);
                    Grip(right,root,new Vector3(-.01f,y,-.095f),Quaternion.Euler(0,-14,0)*palmR);
                    break;
                case CharacterPose.Read: case CharacterPose.Write: case CharacterPose.Clinic:
                    root.localPosition=new Vector3(-.094f,1.08f+.018f*pulse,.378f)*size;
                    root.localRotation=Quaternion.Euler(kind==CharacterPose.Read?-32:-9,pulse*6,0);
                    if(seated && kind==CharacterPose.Write)
                    {
                        // SchoolDesk top is at 0.688 m. Anchor the page independently of child height.
                        float scaleY=Mathf.Max(.1f,visual.localScale.y);
                        root.localPosition=new Vector3(-.094f*size,(.704f-CharacterModel.GroundOffset-visual.parent.localPosition.y)/scaleY,.28f/scaleY);
                        root.localRotation=Quaternion.identity;
                    }
                    Grip(left,root,new Vector3(-.056f,-.035f,-.077f),palmL);
                    if(kind==CharacterPose.Read)
                        Grip(right,root,new Vector3(.245f,-.035f,-.077f),palmR);
                    else
                        Grip(right,root,new Vector3(.17f+.05f*pulse,.116f,-.058f+.015f*Mathf.Cos(t*13)),
                            Quaternion.Euler(-56,-23,-34));
                    break;
                case CharacterPose.Sweep:
                    root.localPosition=new Vector3(.135f+.22f*pulse,1.13f,.46f+.09f*Mathf.Cos(t*4))*size;
                    root.localRotation=Quaternion.Euler(-7,0,-10*pulse);
                    Grip(right,root,new Vector3(.051f,-.013f,-.106f),ahead);
                    Grip(left,root,new Vector3(-.054f,.21f,-.094f),ahead);
                    break;
                case CharacterPose.Bounce:
                    // The surface spins underneath the palm. Keep the wrist above the centre of the ball.
                    float hit=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.59f,.94f,moving.localPosition.y));
                    Grip(right,root,moving.localPosition+new Vector3(.014f,.157f,-.077f),Quaternion.Euler(17,0,0)*palmL,hit);
                    break;
                case CharacterPose.Volley:
                    float contact=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.04f,2.35f,moving.localPosition.y));
                    for(int side=-1;side<=1;side+=2)
                        Grip(side<0?left:right,root,moving.localPosition+new Vector3(side*.12f,-.115f,-.073f),
                            Quaternion.Euler(-143,0,side*22),contact);
                    break;
            }
        }

        public void Release()
        {
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }
    }
}
