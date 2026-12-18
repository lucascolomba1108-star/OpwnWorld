using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Builds the whole body of a character as one skinned mesh: legs, hips, trunk, neck, arms, hands with fingers,
    /// shoes and every layer of clothing. The surface is continuous across knees, elbows, waist and neck (vertices
    /// near a joint are blended between the two bones), so limbs bend instead of hinging like a puppet's.
    /// Geometry is authored in the bind pose (standing, arms down) in body space: origin on the ground between the
    /// feet, +y up, +z forward. Clothing is its own layer with thickness; flat details are laid on the cloth.
    /// </summary>
    public static class CharBody
    {
        public const int Hips = 0, Spine = 1, Head = 2, ArmL = 3, ArmR = 4, ForeL = 5, ForeR = 6,
            ThighL = 7, ThighR = 8, ShinL = 9, ShinR = 10, FootL = 11, FootR = 12, Chest = 13,
            WristL = 14, WristR = 25, BoneCount = 36;

        internal static Vector3 Knuckle(BodySpec b,int side,int digit)
        {
            float x=-side*.002f*b.hand/.18f;
            return digit==4 ? new Vector3(x,-b.hand*.12f,b.handW*.72f) :
                new Vector3(x,-b.hand*(digit==3?.45f:.49f),b.handW*(.72f-digit*.48f));
        }

        internal static Vector3 Phalanx(BodySpec b,int side,int digit)
        {
            if(digit==4) return new Vector3(-side*.012f*b.hand/.18f,-b.hand*.24f,b.handW*.65f);
            return Vector3.down*(FingerLength(b,digit)*.48f);
        }

        static float FingerLength(BodySpec b,int f) => b.hand*(f==0?.44f:f==1?.49f:f==2?.45f:.36f);

        static readonly MeshBuilder B = new MeshBuilder();
        static readonly LoftProfile P = new LoftProfile(), Q = new LoftProfile(), Hip = new LoftProfile(), Hip2 = new LoftProfile(), Thigh = new LoftProfile();
        static readonly Vector3[] Path = new Vector3[16];
        static readonly Vector2[] Radii = new Vector2[16];
        static readonly Vector2[] Pts = new Vector2[24];

        /// <summary>Rest position of every bone in body space (all rest rotations are identity).</summary>
        public static void RestPositions(BodySpec b, Vector3[] rest)
        {
            float waistY = b.hipY + b.waistUp, shY = waistY + b.shoulderY;
            rest[Hips] = new Vector3(0f, b.hipY, 0f);
            rest[Spine] = new Vector3(0f, waistY, 0f);
            rest[Chest] = rest[Spine]+Vector3.up*(b.shoulderY*.43f);
            for(int side=-1;side<=1;side+=2)
            {
                int wrist=side<0?WristL:WristR;
                rest[wrist]=new Vector3(side*b.shoulderHalf,shY-b.upperArm-b.foreArm,0);
                for(int f=0;f<5;f++)
                {
                    int first=wrist+1+2*f;
                    rest[first]=rest[wrist]+Knuckle(b,side,f);
                    rest[first+1]=rest[first]+Phalanx(b,side,f);
                }
            }
            rest[Head] = new Vector3(0f, waistY + b.torsoLen + b.neckLen * 0.35f, 0f);
            rest[ArmL] = new Vector3(-b.shoulderHalf, shY, 0f); rest[ArmR] = new Vector3(b.shoulderHalf, shY, 0f);
            rest[ForeL] = rest[ArmL] - new Vector3(0f, b.upperArm, 0f); rest[ForeR] = rest[ArmR] - new Vector3(0f, b.upperArm, 0f);
            rest[ThighL] = new Vector3(-b.hipHalf, b.hipY, 0f); rest[ThighR] = new Vector3(b.hipHalf, b.hipY, 0f);
            rest[ShinL] = rest[ThighL] - new Vector3(0f, b.thighLen, 0f); rest[ShinR] = rest[ThighR] - new Vector3(0f, b.thighLen, 0f);
            rest[FootL] = rest[ShinL] - new Vector3(0f, b.shinLen, 0f); rest[FootR] = rest[ShinR] - new Vector3(0f, b.shinLen, 0f);
        }

        static Matrix4x4[] Bindposes(BodySpec b)
        {
            var rest = new Vector3[BoneCount];
            RestPositions(b, rest);
            var poses = new Matrix4x4[BoneCount];
            for (int i = 0; i < BoneCount; i++) poses[i] = Matrix4x4.Translate(-rest[i]);
            return poses;
        }

        static float TopThickness(TopKind top)
        {
            switch (top)
            {
                case TopKind.Hoodie: return 0.018f;
                case TopKind.Blazer: return 0.014f;
                case TopKind.Scrubs: case TopKind.Pajama: return 0.010f;
                case TopKind.DressTop: return 0.006f;
                default: return 0.008f;
            }
        }

        static bool LongLegs(CharacterSpec s) => s.bottom == BottomKind.Trousers || s.bottom == BottomKind.Jeans;
        static bool SkirtLike(CharacterSpec s) => s.bottom == BottomKind.Skirt || s.bottom == BottomKind.Dress;

        /// <summary>How far below the waist joint the top garment hangs, in metres.</summary>
        static float TopHem(CharacterSpec s)
        {
            var b = s.body;
            float sc = b.height / 1.8f;
            float hem = s.tucked ? 0.03f : s.top == TopKind.Blazer ? 0.115f * sc : s.top == TopKind.Hoodie ? 0.095f * sc
                : s.top == TopKind.DressTop ? 0.03f * sc : 0.08f * sc;
            return Mathf.Min(hem, b.waistUp + b.thighR * 0.5f);
        }

        static float ShortsLen(CharacterSpec s) => s.body.thighLen * (s.stage <= AgeStage.PreTeen ? 0.6f : 0.7f);

        public static Mesh Build(CharacterSpec s, bool carrying, out long key)
        {
            bool pack = s.backpack && carrying;
            CarryKind carry = carrying ? s.carry : CarryKind.None;
            key = MeshKey.Begin(41).Add(s.lod.level).Add((int)s.stage).Add((int)s.gender).Add(s.build)
                .Add((int)s.top).Add((int)s.bottom).Add((int)s.shoes).Add((int)s.outfit).Add(s.longSleeves).Add(s.tucked).Add(s.socks).Add(s.belt)
                .Add(s.print).Add(s.skirtLen).Add(s.skinRow).Add(s.topRow).Add(s.topTrimRow).Add(s.bottomRow).Add(s.bottomTrimRow)
                .Add(s.shoeRow).Add(s.soleRow).Add(s.sockRow).Add(s.beltRow).Add(s.shirtRow).Add(s.tieRow).Add(s.topBand).Add(s.bottomBand)
                .Add(pack).Add((int)carry).Add(pack || carry != CarryKind.None ? s.bagRow : 0).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body;
            float waistY = b.hipY + b.waistUp, neckY = waistY + b.torsoLen;
            B.Clear();

            // Fabric patterns run along the whole garment, so stripes line up across body and sleeves.
            float bottomLow = LongLegs(s) ? b.ankleH : b.hipY - (SkirtLike(s) ? s.skirtLen * b.thighLen : ShortsLen(s));
            float topLow = s.bottom == BottomKind.Dress ? bottomLow : waistY - TopHem(s);
            B.SetBand(s.topRow, s.topBand, topLow, neckY + 0.02f - topLow);
            B.SetBand(s.bottomRow, s.bottomBand, bottomLow, waistY + 0.03f - bottomLow);

            Leg(s, -1); Leg(s, 1);
            Pelvis(s);
            if (SkirtLike(s)) Skirt(s);
            Torso(s, pack);
            Arm(s, -1, CarryKind.None); Arm(s, 1, carry);
            return CharMeshCache.Store(key, B.ToSkinnedMesh("CharBody", Bindposes(b)));
        }

        // ------------------------------------------------------------------ legs

        /// <summary>Bare leg from the ankle to the hip joint (y = 0 at the hip): calf muscle, knee, tapering thigh.</summary>
        static void LegProfile(BodySpec b, LoftProfile p)
        {
            float L = b.thighLen, S = b.shinLen, t = b.thighR, k = b.kneeR, c = b.calfR, a = b.ankleR;
            p.Clear();
            p.Add(-L - S - 0.012f, a * 0.95f, a * 0.95f, a);
            p.Add(-L - S * 0.90f, a, a * 0.98f, a * 1.05f);
            p.Add(-L - S * 0.70f, Mathf.Lerp(a, c, 0.45f), Mathf.Lerp(a, c, 0.40f), Mathf.Lerp(a, c, 0.60f) * 1.06f);
            p.Add(-L - S * 0.44f, c * 0.97f, c * 0.90f, c * 1.20f);
            p.Add(-L - S * 0.24f, c, c * 0.95f, c * 1.16f);
            p.Add(-L - S * 0.07f, k * 0.95f, k * 1.03f, k * 0.98f);
            p.Add(-L, k, k * 1.10f, k * 0.98f);
            p.Add(-L * 0.86f, Mathf.Lerp(k, t, 0.16f), Mathf.Lerp(k, t, 0.20f), Mathf.Lerp(k, t, 0.14f));
            p.Add(-L * 0.56f, Mathf.Lerp(k, t, 0.60f), Mathf.Lerp(k, t, 0.60f), Mathf.Lerp(k, t, 0.64f));
            // The top of the thigh nearly fills the hip on its side; it tucks in above the joint, inside the garment.
            float top = Mathf.Max(t, b.hipHalf * 0.95f);
            p.Add(-L * 0.24f, Mathf.Lerp(t * 0.98f, top, 0.5f), t * 0.98f, t * 1.10f);
            p.Add(0f, top, t * 0.98f, t * 1.14f);
            p.Add(t * 0.22f, top * 0.92f, t * 0.88f, t * 1.00f);
            p.Add(t * 0.45f, top * 0.72f, t * 0.66f, t * 0.74f);
        }

        static void Leg(CharacterSpec s, int side)
        {
            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f, L = b.thighLen, S = b.shinLen;
            int thigh = side < 0 ? ThighL : ThighR, shin = thigh + 2, foot = thigh + 4;
            float kneeY = b.hipY - L, bend = 0.06f * sc;
            bool bareAnkle = s.shoes == ShoeKind.Flat || s.shoes == ShoeKind.Slipper || !s.socks;
            B.Push(new Vector3(side * b.hipHalf, b.hipY, 0f));
            LegProfile(b, P);
            float yJoin = -b.thighR * 1.40f;        // where a trouser leg hands over to its half of the hips

            if (LongLegs(s))
            {
                // Trouser leg: follows the thigh, then falls straighter than the calf towards an open hem.
                bool jeans = s.bottom == BottomKind.Jeans;
                float loose = jeans ? 0.006f : 0.010f, hem = -L - S + 0.045f * sc;
                float opening = jeans ? b.ankleR * 1.55f : b.kneeR * 0.94f;
                Q.Clear();
                for (int i = -1; i < P.Count; i++)
                {
                    var k = i < 0 ? P.AtY(hem) : P.Key(i);
                    if (i >= 0 && k.y <= hem + 0.012f) continue;
                    bool last = k.y >= yJoin - 0.004f;
                    if (last) k = P.AtY(yJoin);
                    float below = Mathf.Clamp01((-L - k.y) / Mathf.Max(0.01f, -L - hem));     // 0 at the knee, 1 at the hem
                    float min = k.y < -L ? Mathf.Lerp(b.kneeR * (jeans ? 0.97f : 1.02f), opening, below) : 0f;
                    Q.Add(k.y, Mathf.Max(k.rx + loose, min), Mathf.Max(k.rzF + loose, min), Mathf.Max(k.rzB + loose, min));
                    if (last) break;
                }
                B.Paint(s.bottomRow, 0.74f, 0.10f);
                int legFirst = B.Vertices.Count;
                B.Loft(Q, lod.radLimb, lod.sub, CapKind.Flat, CapKind.None);
                B.LevelRing(legFirst + (Q.Count - 1) * Mathf.Max(1, lod.sub) * lod.radLimb, lod.radLimb);
                if (lod.fine && jeans)
                {
                    // Rolled cuff.
                    var c0 = Q.Key(0);
                    Q.Clear();
                    Q.Add(hem - 0.002f, c0.rx + 0.005f, c0.rzF + 0.005f, c0.rzB + 0.005f);
                    Q.Add(hem + 0.03f * sc, c0.rx + 0.004f, c0.rzF + 0.004f, c0.rzB + 0.004f);
                    B.Paint(s.bottomTrimRow, 0.75f, 0.10f);
                    B.Loft(Q, lod.radLimb, 1, CapKind.Flat, CapKind.Flat);
                }
                B.BindJoint(thigh, shin, kneeY, bend);
                TrouserHalf(s, side, yJoin);

                // Ankle or sock showing under the hem.
                Q.Clear();
                Q.Add(-L - S - 0.012f, b.ankleR * 0.97f, b.ankleR * 0.97f, b.ankleR * 1.02f);
                Q.Add(hem + 0.05f * sc, b.ankleR * 1.04f, b.ankleR * 1.02f, b.ankleR * 1.10f);
                B.Paint(bareAnkle ? s.skinRow : s.sockRow, 0.75f, 0.08f);
                B.Loft(Q, lod.radLimb, 1, CapKind.None, CapKind.None);
                B.BindRigid(shin);
            }
            else
            {
                B.Paint(s.skinRow, 0.75f, 0.08f);
                if (s.bottom == BottomKind.Shorts)
                {
                    // The upper thigh is rigid while the waistband blends with the pelvis.
                    // Stop the hidden skin just inside the hem so a high knee cannot pierce the fabric.
                    float len = ShortsLen(s);
                    float tuck = -len + .032f*sc;
                    Q.Clear();
                    for(int i=0;i<P.Count;i++)
                    {
                        var ring=P.Key(i);
                        if(ring.y>=tuck-.006f) break;
                        Q.Add(ring.y,ring.rx,ring.rzF,ring.rzB);
                    }
                    var edge=P.AtY(tuck);
                    Q.Add(tuck,edge.rx,edge.rzF,edge.rzB);
                    B.Loft(Q,lod.radLimb,lod.sub,CapKind.None,CapKind.None);
                    Q.Clear();
                    for (int i = -1; i < P.Count; i++)
                    {
                        var k = i < 0 ? P.AtY(-len) : P.Key(i);
                        if (i >= 0 && k.y <= -len + 0.012f) continue;
                        bool last = k.y >= yJoin - 0.004f;
                        if (last) k = P.AtY(yJoin);
                        float ease = LegEase(s, k.y);
                        Q.Add(k.y, k.rx + ease, k.rzF + ease, k.rzB + ease, 2f, k.cx);
                        if (last) break;
                    }
                    B.Paint(s.bottomRow, 0.74f, 0.10f);
                    int legFirst = B.Vertices.Count;
                    B.Loft(Q, lod.radLimb, lod.sub, CapKind.Flat, CapKind.None);
                    B.LevelRing(legFirst + (Q.Count - 1) * Mathf.Max(1, lod.sub) * lod.radLimb, lod.radLimb);
                }
                else B.Loft(P, lod.radLimb, lod.sub, CapKind.None, CapKind.Apex, 0f, b.thighR * 0.2f);
                B.BindJoint(thigh, shin, kneeY, bend);
                if (s.bottom == BottomKind.Shorts) TrouserHalf(s, side, yJoin);
                if (!bareAnkle)
                {
                    float top = -L - S + (s.stage <= AgeStage.PreTeen || s.outfit == OutfitKind.SchoolUniform ? 0.12f : 0.08f) * sc;
                    var a = P.AtY(top);
                    Q.Clear();
                    Q.Add(-L - S - 0.012f, b.ankleR + 0.004f, b.ankleR + 0.004f, b.ankleR + 0.006f);
                    Q.Add((top - L - S) * 0.5f, b.ankleR * 1.02f + 0.004f, b.ankleR + 0.004f, b.ankleR * 1.08f + 0.004f);
                    Q.Add(top, a.rx + 0.004f, a.rzF + 0.004f, a.rzB + 0.004f);
                    B.Paint(s.sockRow, 0.75f, 0.08f);
                    B.Loft(Q, lod.radLimb, 1, CapKind.None, CapKind.Flat);
                    B.BindRigid(shin);
                }
            }

            B.Push(new Vector3(0f, -L - S, 0f));
            AddShoe(s);
            B.Pop();
            B.BindRigid(foot);
            B.Pop();
        }

        /// <summary>Shoe in ankle space: the sole rests at y = -ankleH, the toe points to +z.</summary>
        static void AddShoe(CharacterSpec s)
        {
            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f, Lf = b.footLen, w = b.footW;
            float soleT = (s.shoes == ShoeKind.Sneaker ? 0.022f : s.shoes == ShoeKind.Slipper ? 0.012f : 0.013f) * sc;
            float hScale = s.shoes == ShoeKind.Sneaker ? 1f : s.shoes == ShoeKind.Dress ? 0.86f : s.shoes == ShoeKind.Flat ? 0.5f : 0.9f;
            float wScale = s.shoes == ShoeKind.Slipper ? 1.12f : s.shoes == ShoeKind.Dress ? 0.94f : 1f;
            int radial = lod.fine ? 14 : 6;
            float ground = -b.ankleH;

            // Sole (the loft's +y is turned towards the toe, its front faces the ground).
            B.Push(new Vector3(0f, ground + soleT * 0.5f, 0f), new Vector3(90f, 0f, 0f));
            Q.Clear();
            Q.Add(-0.27f * Lf, w * 0.72f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            Q.Add(-0.12f * Lf, w * 0.90f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            Q.Add(0.25f * Lf, w * 1.02f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            Q.Add(0.54f * Lf, w * 1.0f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            Q.Add(0.69f * Lf, w * 0.70f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            B.Paint(s.shoes == ShoeKind.Sneaker ? s.soleRow : s.shoeRow, s.shoes == ShoeKind.Sneaker ? 0.75f : 0.5f, 0.10f);
            B.Loft(Q, radial, 1, CapKind.Apex, CapKind.Apex, 0.012f * sc, 0.014f * sc);
            B.Pop();

            if (s.shoes == ShoeKind.Dress && lod.fine)
            {
                B.Paint(s.shoeRow, 0.45f, 0.10f);
                B.RoundedBox(new Vector3(0f, ground + soleT * 0.5f - 0.001f, -0.17f * Lf), new Vector3(w * 0.78f, soleT * 0.5f + 0.004f * sc, 0.1f * Lf), 5f, 8, 4);
            }

            // Upper.
            B.Push(new Vector3(0f, ground + soleT, 0f), new Vector3(90f, 0f, 0f));
            Q.Clear();
            float low = 0.004f;
            Q.Add(-0.26f * Lf, w * 0.68f * wScale, low, 0.054f * sc * hScale, 2.3f);
            Q.Add(-0.10f * Lf, w * 0.85f * wScale, low, 0.062f * sc * hScale, 2.3f);
            Q.Add(0.12f * Lf, w * 0.93f * wScale, low, 0.058f * sc * hScale, 2.3f);
            Q.Add(0.36f * Lf, w * 0.97f * wScale, low, 0.042f * sc * Mathf.Lerp(hScale, 1f, 0.5f), 2.3f);
            Q.Add(0.56f * Lf, w * 0.90f * wScale, low, 0.032f * sc * Mathf.Lerp(hScale, 1f, 0.5f), 2.3f);
            Q.Add(0.67f * Lf, w * 0.64f * wScale, low, 0.022f * sc, 2.3f);
            B.Paint(s.shoeRow, 0.75f, 0.14f);
            B.Loft(Q, radial, lod.fine ? 2 : 1, CapKind.Apex, CapKind.Apex, 0.012f * sc, 0.012f * sc);
            B.Pop();

            if (s.shoes == ShoeKind.Flat)
            {
                // Top of the foot showing in a low-cut shoe.
                B.Paint(s.skinRow, 0.75f, 0.08f);
                B.Ellipsoid(new Vector3(0f, ground + soleT + 0.026f * sc, 0.1f * Lf), new Vector3(w * 0.78f, 0.03f * sc, 0.26f * Lf), lod.fine ? 10 : 5, lod.fine ? 5 : 3);
            }
            else if (s.shoes == ShoeKind.Sneaker && lod.fine)
            {
                // Toe bumper and tongue.
                B.Paint(s.soleRow, 0.76f, 0.12f);
                B.Ellipsoid(new Vector3(0f, ground + soleT + 0.010f * sc, 0.6f * Lf), new Vector3(w * 0.74f, 0.018f * sc, 0.085f * Lf), 10, 4);
                B.Push(new Vector3(0f, ground + soleT + 0.05f * sc, 0.17f * Lf), new Vector3(24f, 0f, 0f));
                B.Ellipsoid(Vector3.zero, new Vector3(w * 0.42f, 0.01f * sc, 0.13f * Lf), 10, 4);
                B.Pop();
            }
            else if (s.shoes == ShoeKind.Slipper && lod.fine)
            {
                B.Paint(s.whiteRow, 0.75f, 0.12f);
                B.Ellipsoid(new Vector3(0f, ground + soleT + 0.042f * sc, 0.2f * Lf), new Vector3(w * 0.5f, 0.014f * sc, 0.07f * Lf), 8, 4);
            }
        }

        // ------------------------------------------------------------------ hips

        /// <summary>Hips from the crotch to just above the waist, y = 0 at the hip joints.</summary>
        static void HipProfile(BodySpec b, LoftProfile p)
        {
            float crotch = -b.thighR * 0.95f;
            p.Clear();
            // Between the legs the front stays upright, a little behind the front of the thighs (the fly of a pair of
            // trousers); TrouserHalf builds each leg's half of this shape.
            float fly = b.thighR * 0.95f;
            float seat = b.hipRz * (b.hipRx > b.waistRx * 1.2f ? 1.30f : 1.22f);      // buttocks, fuller on wide hips
            p.Add(crotch, b.hipRx * 0.70f, fly * 0.80f, seat * 0.80f, 2.3f);
            p.Add(crotch * 0.5f, b.hipRx * 0.86f, fly * 0.88f, seat, 2.35f);
            p.Add(-0.004f, b.hipRx * 0.96f, fly * 0.97f, seat, 2.4f);
            p.Add(0.030f, b.hipRx * 0.99f, Mathf.Max(b.hipRz * 0.95f, fly * 1.08f), seat * 0.94f, 2.4f);
            p.Add(b.waistUp * 0.55f, Mathf.Lerp(b.hipRx, b.waistRx, 0.6f), Mathf.Lerp(b.hipRz, b.waistRz, 0.6f) + b.belly * 0.7f,
                Mathf.Lerp(b.hipRz * 1.08f, b.waistRz, 0.6f), 2.4f);
            p.Add(b.waistUp + 0.025f, b.waistRx, b.waistRz + b.belly, b.waistRz * 0.95f, 2.4f);
        }

        static void Pelvis(CharacterSpec s)
        {
            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f;
            B.Push(new Vector3(0f, b.hipY, 0f));
            HipProfile(b, Hip);
            P.CopyFrom(Hip).Inflate(0.006f);
            SurfaceFn front = P.Front, back = P.Back;
            if (SkirtLike(s))
            {
                // Under a skirt: plain briefs. Trousers and shorts build the hips as part of each leg (TrouserHalf).
                B.Paint(s.bottomRow, 0.74f, 0f);
                B.Loft(P, lod.radTorso, lod.sub, CapKind.Apex, CapKind.Flat, 0.02f * sc);
            }

            if (s.belt)
            {
                var top = P.Key(P.Count - 1);
                Q.Clear();
                Q.Add(top.y - 0.034f * sc, top.rx + 0.005f, top.rzF + 0.005f, top.rzB + 0.005f, top.n);
                Q.Add(top.y + 0.002f, top.rx + 0.005f, top.rzF + 0.005f, top.rzB + 0.005f, top.n);
                B.Paint(s.beltRow, 0.72f, 0.10f);
                B.Loft(Q, lod.radTorso, 1, CapKind.Flat, CapKind.Flat);
                B.Paint(s.metalRow, 0.8f, 0.10f);
                B.RoundedBox(new Vector3(0f, top.y - 0.016f * sc, top.rzF + 0.006f), new Vector3(0.017f * sc, 0.014f * sc, 0.004f), 6f, 8, 4);
            }
            if (lod.fine && !SkirtLike(s))
            {
                // Front pocket openings and back pockets.
                B.Paint(s.bottomTrimRow, 0.7f, 0f);
                B.DecalFacing(Vector3.forward);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float t = i / 5f;
                        Pts[i] = new Vector2(side * Mathf.Lerp(b.hipRx * 0.5f, b.hipRx * 0.9f, t), Mathf.Lerp(b.waistUp * 0.62f, b.waistUp * 0.12f, t * t));
                    }
                    B.DecalStroke(front, Pts, 6, 0.006f, 0.006f, 0.006f, 0.003f);
                }
                B.DecalFacing(Vector3.back);
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = side * b.hipRx * 0.45f, py = b.waistUp * 0.2f, pw = 0.036f * sc, ph = 0.04f * sc;
                    Pts[0] = new Vector2(px - pw, py + ph); Pts[1] = new Vector2(px - pw, py - ph * 0.6f); Pts[2] = new Vector2(px, py - ph);
                    Pts[3] = new Vector2(px + pw, py - ph * 0.6f); Pts[4] = new Vector2(px + pw, py + ph);
                    B.DecalPoly(back, Pts, 5, 0.003f);
                }
                B.DecalFacing(Vector3.forward);
            }
            B.Pop();
            B.BindJoint(Spine, Hips, b.hipY + b.waistUp, 0.05f * sc);
        }

        /// <summary>How much looser than the bare leg the garment on it is, at a height above the hip joint.</summary>
        static float LegEase(CharacterSpec s, float y)
        {
            if (LongLegs(s)) return s.bottom == BottomKind.Jeans ? 0.006f : 0.010f;
            if (s.bottom == BottomKind.Shorts)
                return Mathf.Lerp(0.020f, 0.010f, Mathf.Clamp01(1f + y / ShortsLen(s))) * s.body.height / 1.8f;
            return 0.002f;
        }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>How far a ray from a hip joint (at x = <paramref name="hx"/> in the hips' own frame) travels before it leaves the outline of the hips.</summary>
        static float HipReach(LoftProfile.Ring h, float hx, float dx, float dz)
        {
            float rz = dz >= 0f ? h.rzF : h.rzB;
            if (Mathf.Pow(Mathf.Abs(hx) / h.rx, h.n) >= 1f) return 0f;
            float lo = 0f, hi = 2f * (h.rx + Mathf.Max(h.rzF, h.rzB));
            for (int it = 0; it < 16; it++)
            {
                float k = (lo + hi) * 0.5f;
                float f = Mathf.Pow(Mathf.Abs(hx + k * dx) / h.rx, h.n) + Mathf.Pow(Mathf.Abs(k * dz) / rz, h.n);
                if (f < 1f) lo = k; else hi = k;
            }
            return (lo + hi) * 0.5f;
        }

        /// <summary>
        /// One half of the top of a pair of trousers or shorts, built as the continuation of its leg: from just
        /// below the crotch the tube opens out into its half of the hips (flat against the other half along the
        /// middle) and runs up to the waistband. The cloth is one surface from the waist down each leg, so nothing
        /// cuts through anything at the hips. Called inside the leg's own frame (origin at the hip joint).
        /// </summary>
        static void TrouserHalf(CharacterSpec s, int side, float yJoin)
        {
            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f, t = b.thighR, hx = b.hipHalf, crotch = -t * 0.95f;
            LegProfile(b, Thigh);
            HipProfile(b, Hip);
            Hip2.CopyFrom(Hip).Inflate(0.006f);
            float yTop = Hip2.Key(Hip2.Count - 1).y, yLeg = Thigh.Key(Thigh.Count - 1).y, yClosed = crotch + 0.15f * t;
            int n = lod.radLimb, rings = lod.level == 0 ? 18 : lod.fine ? 11 : 7;
            // Two columns run up the middle of the body, front and back, where the halves meet.
            int iF = Mathf.Min(n - 1, Mathf.RoundToInt(n * 315f / 360f)), iB = Mathf.Min(iF - 1, Mathf.RoundToInt(n * 225f / 360f));
            const float tau = Mathf.PI * 2f;
            var pts = B.Begin(rings, n);
            for (int j = 0; j < rings; j++)
            {
                float y = Mathf.Lerp(yJoin, yTop, j / (float)(rings - 1));
                float closed = Smooth((y - yJoin) / (yClosed - yJoin));
                var h = Hip2.AtY(y);
                bool leg = y <= yLeg;
                var k = Thigh.AtY(Mathf.Min(y, yLeg));
                float ease = LegEase(s, y), trx = k.rx + ease, tzF = k.rzF + ease, tzB = k.rzB + ease;
                float aF = Mathf.Atan2(-hx / trx, h.rzF / tzF) + tau, aB = Mathf.Atan2(-hx / trx, -h.rzB / tzB) + tau;
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * tau / n;
                    float a1 = i <= iB ? aB * i / iB : i <= iF ? Mathf.Lerp(aB, aF, (i - iB) / (float)(iF - iB)) : Mathf.Lerp(aF, tau, (i - iF) / (float)(n - iF));
                    float a = Mathf.Lerp(a0, a1, closed), sn = Mathf.Sin(a), cs = Mathf.Cos(a);
                    float tx = trx * sn, tz = (cs >= 0f ? tzF : tzB) * cs;
                    float rt = Mathf.Sqrt(tx * tx + tz * tz), dx = tx / rt, dz = tz / rt;
                    float target = Mathf.Max(leg ? rt : 0f, HipReach(h, hx, dx, dz));
                    if (dx < -1e-4f) target = Mathf.Min(target, hx / -dx);
                    float r = leg ? Mathf.Lerp(rt, target, closed) : target;
                    pts[j * n + i] = new Vector3(side * dx * r, y, dz * r);
                }
            }
            int first = B.Vertices.Count;
            B.Paint(s.bottomRow, 0.74f, 0.10f);
            B.Grid(rings, n, CapKind.None, Vector3.zero, CapKind.Flat, Vector3.zero);
            B.LevelRing(first, n);
            // Along the middle the two halves share their shading, so no seam shows on the front; a faint one stays at the back.
            for (int j = 0; j < rings; j++)
            {
                float closed = Smooth((Mathf.Lerp(yJoin, yTop, j / (float)(rings - 1)) - yJoin) / (yClosed - yJoin));
                for (int e = 0; e < 2; e++)
                {
                    int v = first + j * n + (e == 0 ? iF : iB);
                    Vector3 nr = B.Normals[v];
                    B.Normals[v] = Vector3.Lerp(nr, new Vector3(0f, nr.y, e == 0 ? 1f : -1f), closed * (e == 0 ? 1f : 0.75f)).normalized;
                }
            }
            int thigh = side < 0 ? ThighL : ThighR;
            B.BindChain(Spine, Hips, thigh, b.hipY + b.waistUp, 0.05f * sc, b.hipY + crotch + 0.35f * t, 0.55f * t);
        }

        static void Skirt(CharacterSpec s)
        {
            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f, len = s.skirtLen * b.thighLen;
            float flare = s.stage == AgeStage.Elder ? 1.10f : 1.22f;
            B.Push(new Vector3(0f, b.hipY, 0f));
            HipProfile(b, Hip);
            var mid = Hip.AtY(b.waistUp * 0.55f); var top = Hip.Key(Hip.Count - 1);
            Q.Clear();
            Q.Add(-len, b.hipRx * flare + 0.02f * sc, b.hipRz * (flare + 0.10f) + 0.02f * sc, b.hipRz * (flare + 0.16f) + 0.02f * sc, 2.2f);
            Q.Add(-len * 0.5f, b.hipRx * Mathf.Lerp(1f, flare, 0.55f) + 0.018f, b.hipRz * Mathf.Lerp(1f, flare + 0.10f, 0.55f) + 0.018f,
                b.hipRz * Mathf.Lerp(1.10f, flare + 0.16f, 0.55f) + 0.018f, 2.2f);
            Q.Add(0.012f, b.hipRx + 0.017f, b.hipRz + 0.017f, b.hipRz * 1.10f + 0.017f, 2.3f);
            Q.Add(mid.y, mid.rx + 0.016f, mid.rzF + 0.016f, mid.rzB + 0.016f, 2.4f);
            Q.Add(top.y + 0.006f, top.rx + 0.014f, top.rzF + 0.014f, top.rzB + 0.014f, 2.4f);
            B.Paint(s.bottomRow, 0.74f, 0.10f);
            B.Loft(Q, lod.radTorso, lod.sub + 1, CapKind.Flat, CapKind.Flat);
            B.Pop();
            B.BindSkirt(Hips, ThighL, ThighR, Spine, b.hipY, b.hipY - len, 0.8f, b.hipY + b.waistUp, 0.05f * sc);
        }

        // ------------------------------------------------------------------ trunk

        /// <summary>Top garment from its hem to the neck opening, y = 0 at the waist joint. Returns the body, already clothed.</summary>
        static void TorsoProfile(CharacterSpec s, LoftProfile p)
        {
            var b = s.body;
            float sc = b.height / 1.8f, T = b.torsoLen, th = TopThickness(s.top), hem = TopHem(s);
            HipProfile(b, Hip);
            p.Clear();
            if (s.tucked)
            {
                // Tucked in: the cloth disappears inside the waistband and blouses slightly above it.
                p.Add(-hem, b.waistRx - 0.004f - th, b.waistRz + b.belly - 0.004f - th, b.waistRz - 0.004f - th, 2.4f);
                p.Add(0.024f, b.waistRx - 0.001f - th, b.waistRz + b.belly - 0.001f - th, b.waistRz - 0.001f - th, 2.4f);
                p.Add(0.052f, b.waistRx + 0.009f - th, b.waistRz + b.belly + 0.009f - th, b.waistRz + 0.009f - th, 2.4f);
            }
            else
            {
                // Worn outside: the hem hangs clear of the hips.
                // A skirt has an extra shell above the hips. Keep the untucked
                // garment outside that shell as the pelvis rotates.
                float ease = (s.bottom==BottomKind.Skirt ? .029f : .020f) - th;
                for (int i = 0; i < 3; i++)
                {
                    float y = i == 0 ? -hem : i == 1 ? -hem * 0.4f : 0.03f;
                    var r = Hip.AtY(b.waistUp + y);
                    // A little more room in front, where the thighs come forward when walking or stooping.
                    p.Add(y, r.rx + ease, Mathf.Max(r.rzF, b.thighR * 1.02f) + ease + (i < 2 ? 0.006f : 0f), r.rzB + ease, 2.25f);
                }
            }
            float e2 = s.tucked ? 0.003f : 0.006f;
            p.Add(T * 0.24f, Mathf.Lerp(b.waistRx, b.chestRx, 0.22f) + e2, Mathf.Lerp(b.waistRz, b.chestRz, 0.25f) + b.belly * 0.8f + b.bust * 0.1f + e2,
                Mathf.Lerp(b.waistRz, b.chestRz, 0.25f) * 0.95f + e2, 2.2f);
            p.Add(T * 0.42f, Mathf.Lerp(b.waistRx, b.chestRx, 0.66f), Mathf.Lerp(b.waistRz, b.chestRz, 0.66f) + b.belly * 0.4f + b.bust * 0.6f,
                Mathf.Lerp(b.waistRz, b.chestRz, 0.66f), 2.2f);
            float pecs = s.gender == Gender.Male && s.stage >= AgeStage.Teen ? 0.006f * sc : 0f;
            p.Add(T * 0.58f, b.chestRx, b.chestRz + b.bust + pecs, b.chestRz * 1.05f, 2.15f);
            p.Add(T * 0.72f, Mathf.Lerp(b.chestRx, b.shoulderHalf * 0.97f, 0.7f), b.chestRz * 0.95f + b.bust * 0.45f + pecs * 0.6f, b.chestRz * 1.05f, 2.12f);
            // The shoulder line slopes from the base of the neck down to the top of the arm: the trunk covers the
            // arm's ball joint and the arm's rounded top continues the slope.
            float capY = Mathf.Min(b.shoulderY + b.armR * 0.91f, T - 0.018f * sc), neckX = b.neckR * 1.22f;
            p.Add(capY, b.shoulderHalf * 1.045f, b.chestRz * 0.72f + b.bust * 0.08f, b.chestRz * 0.88f, 2.1f);
            p.Add(Mathf.Lerp(capY, T, 0.55f), Mathf.Lerp(b.shoulderHalf * 0.98f, neckX, 0.55f), b.chestRz * 0.58f, b.chestRz * 0.74f, 2.05f);
            p.Add(T + 0.004f * sc, neckX, b.neckR * 1.15f, b.neckR * 1.22f, 2f);
            p.Inflate(th);
        }

        static void Torso(CharacterSpec s, bool pack)
        {
            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f, T = b.torsoLen, waistY = b.hipY + b.waistUp, hemY = -TopHem(s);
            bool female = s.gender == Gender.Female;
            B.Push(new Vector3(0f, waistY, 0f));
            TorsoProfile(s, P);
            SurfaceFn front = P.Front, back = P.Back;

            B.Paint(s.topRow, 0.75f, 0.10f);
            B.Loft(P, lod.radTorso, lod.sub, CapKind.Flat, CapKind.Flat);

            const float lift = 0.0035f;
            B.DecalFacing(Vector3.forward);
            bool collar = s.top == TopKind.Polo || s.top == TopKind.Shirt || s.top == TopKind.Pajama || s.top == TopKind.Blazer;
            bool vNeck = s.top == TopKind.Scrubs || s.top == TopKind.DressTop || s.top == TopKind.Blazer;
            if (lod.fine && !s.tucked && s.top!=TopKind.DressTop)
            {
                float span=b.waistRx*.86f;
                for(int row=0;row<2;row++)
                {
                    B.Paint(s.topRow,row==0?.54f:.91f,0f);
                    float y=hemY+(.009f+.004f*row)*sc;
                    B.DecalLine(front,new Vector2(-span,y),new Vector2(span,y),.0027f*sc,lift,18);
                }
                // Short tapered creases where the fabric gathers over the hips.
                for(int side=-1;side<=1;side+=2)
                for(int fold=0;fold<2;fold++)
                {
                    float y=hemY+(.04f+.041f*fold)*sc;
                    for(int k=0;k<6;k++)
                    {
                        float t=k/5f;
                        Pts[k]=new Vector2(side*span*(.96f-t*(side<0?.64f:.49f)),
                            y+sc*(.017f*t*t-.038f*t+.006f*side*t));
                    }
                    B.Paint(s.topRow,.55f,0f);
                    B.DecalStroke(front,Pts,6,.001f,.005f*sc,.0004f,lift);
                }
            }
            if (vNeck)
            {
                bool blazer = s.top == TopKind.Blazer;
                float w = (blazer ? 0.055f : 0.042f) * sc, d = (blazer ? 0.15f : 0.075f) * sc, y0 = T - 0.012f * sc;
                // Opening of the neckline: skin, or the shirt worn under a blazer.
                Pts[0] = new Vector2(-w, y0); Pts[1] = new Vector2(-w * 0.5f, y0 - d * 0.5f); Pts[2] = new Vector2(0f, y0 - d);
                Pts[3] = new Vector2(w * 0.5f, y0 - d * 0.5f); Pts[4] = new Vector2(w, y0); Pts[5] = new Vector2(0f, y0 + 0.006f * sc);
                B.Paint(blazer ? s.shirtRow : s.skinRow, blazer ? 0.8f : 0.72f, 0f);
                B.DecalPoly(front, Pts, 6, lift);
                if (lod.fine || blazer)
                {
                    // Lapels / neckline trim.
                    B.Paint(s.topTrimRow, 0.7f, 0f);
                    float lw = blazer ? 0.026f * sc : 0.009f * sc;
                    B.DecalLine(front, new Vector2(-w - lw * 0.3f, y0 + 0.004f), new Vector2(0f, y0 - d - lw * 0.2f), lw, lift + 0.0012f, 6);
                    B.DecalLine(front, new Vector2(w + lw * 0.3f, y0 + 0.004f), new Vector2(0f, y0 - d - lw * 0.2f), lw, lift + 0.0012f, 6);
                }
                if (blazer && !female)
                {
                    float tw = 0.014f * sc;
                    Pts[0] = new Vector2(-tw * 0.7f, y0 - 0.004f); Pts[1] = new Vector2(-tw, y0 - d * 0.75f); Pts[2] = new Vector2(0f, y0 - d * 0.97f);
                    Pts[3] = new Vector2(tw, y0 - d * 0.75f); Pts[4] = new Vector2(tw * 0.7f, y0 - 0.004f);
                    B.Paint(s.tieRow, 0.75f, 0f);
                    B.DecalPoly(front, Pts, 5, lift + 0.0008f, 0.002f);
                }
                if (blazer && lod.fine)
                {
                    B.Paint(s.darkRow, 0.6f, 0f);
                    B.DecalEllipse(front, 0f, y0 - d - 0.03f * sc, 0.008f * sc, 0.008f * sc, 0f, lift, 0.003f, 8);
                    B.DecalEllipse(front, 0f, y0 - d - 0.075f * sc, 0.008f * sc, 0.008f * sc, 0f, lift, 0.003f, 8);
                }
            }

            if (s.top == TopKind.Polo || s.top == TopKind.Shirt || s.top == TopKind.Pajama)
            {
                // Placket and buttons.
                float y0 = T - 0.03f * sc, len = s.top == TopKind.Polo ? 0.085f * sc : (y0 - hemY - 0.01f);
                B.Paint(s.topRow, 0.64f, 0f);
                B.DecalLine(front, new Vector2(0f, y0), new Vector2(0f, y0 - len), 0.02f * sc, lift, lod.fine ? 8 : 3);
                if (lod.fine)
                {
                    int buttons = s.top == TopKind.Polo ? 2 : 5;
                    B.Paint(s.top == TopKind.Pajama ? s.topTrimRow : s.whiteRow, 0.78f, 0f);
                    for (int i = 0; i < buttons; i++)
                        B.DecalEllipse(front, 0f, y0 - len * (i + 0.5f) / buttons, 0.0065f * sc, 0.0065f * sc, 0f, lift + 0.001f, 0.0025f, 8);
                    // Chest pocket on the wearer's left.
                    float px = -b.chestRx * 0.5f, py = T * 0.62f, pw = 0.03f * sc, ph = 0.034f * sc;
                    Pts[0] = new Vector2(px - pw, py + ph); Pts[1] = new Vector2(px - pw, py - ph * 0.7f); Pts[2] = new Vector2(px, py - ph);
                    Pts[3] = new Vector2(px + pw, py - ph * 0.7f); Pts[4] = new Vector2(px + pw, py + ph);
                    B.Paint(s.topRow, 0.66f, 0f);
                    B.DecalPoly(front, Pts, 5, lift);
                }
            }
            else if (s.top == TopKind.Scrubs && lod.fine)
            {
                float px = -b.chestRx * 0.48f, py = T * 0.6f, pw = 0.034f * sc, ph = 0.036f * sc;
                Pts[0] = new Vector2(px - pw, py + ph); Pts[1] = new Vector2(px - pw, py - ph); Pts[2] = new Vector2(px + pw, py - ph); Pts[3] = new Vector2(px + pw, py + ph);
                B.Paint(s.topRow, 0.64f, 0f);
                B.DecalPoly(front, Pts, 4, lift);
            }
            else if (s.top == TopKind.Hoodie)
            {
                // Kangaroo pocket and drawstrings.
                float y1 = T * 0.30f, y0 = Mathf.Max(hemY + 0.03f * sc, T * 0.04f), w0 = b.waistRx * 0.62f, w1 = b.waistRx * 0.42f;
                Pts[0] = new Vector2(-w0, y0); Pts[1] = new Vector2(0f, y0); Pts[2] = new Vector2(w0, y0); Pts[3] = new Vector2(w1, y1);
                Pts[4] = new Vector2(0f, y1); Pts[5] = new Vector2(-w1, y1);
                B.Paint(s.topRow, 0.66f, 0f);
                B.DecalPoly(front, Pts, 6, lift);
                if (lod.fine)
                {
                    B.Paint(s.whiteRow, 0.76f, 0f);
                    B.DecalLine(front, new Vector2(-0.022f * sc, T - 0.02f * sc), new Vector2(-0.026f * sc, T - 0.1f * sc), 0.006f * sc, lift, 4);
                    B.DecalLine(front, new Vector2(0.022f * sc, T - 0.02f * sc), new Vector2(0.026f * sc, T - 0.085f * sc), 0.006f * sc, lift, 4);
                }
            }

            // Sewn pocket on plain tees. Follow the mesh profile so the stitches bend with the chest.
            if (lod.fine && s.top == TopKind.TShirt && s.print == 0 && s.outfit == OutfitKind.Casual)
            {
                float px = -b.chestRx*.46f, py = T*.59f, w = b.chestRx*.23f, h = T*.098f;
                Pts[0] = new Vector2(px-w,py+h);
                Pts[1] = new Vector2(px-w,py-h*.64f);
                Pts[2] = new Vector2(px,py-h);
                Pts[3] = new Vector2(px+w,py-h*.64f);
                Pts[4] = new Vector2(px+w,py+h);
                B.Paint(s.topRow,.65f,0);
                B.DecalPoly(front,Pts,5,lift);
                B.Paint(s.topTrimRow,.56f,0);
                B.DecalLine(front,Pts[0],Pts[4],.008f*sc,lift+.001f,6);
                B.Paint(s.topRow,.93f,0);
                B.DecalStroke(front,Pts,5,.002f*sc,.002f*sc,.002f*sc,lift+.001f);
            }
            if (s.top == TopKind.TShirt && s.print != 0)
            {
                float py = T * 0.56f, r = 0.048f * sc;
                B.Paint(s.print == 4 ? s.topTrimRow : s.whiteRow, 0.76f, 0f);
                if (s.print == 1) B.DecalEllipse(front, 0f, py, r, r, 0f, lift, 0f, lod.fine ? 18 : 8, 2);
                else if (s.print == 2)
                {
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (90f + i * 36f) * Mathf.Deg2Rad, rr = i % 2 == 0 ? r * 1.15f : r * 0.5f;
                        Pts[i] = new Vector2(Mathf.Cos(a) * rr, py + Mathf.Sin(a) * rr);
                    }
                    B.DecalPoly(front, Pts, 10, lift);
                }
                else if (s.print == 3)
                {
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * Mathf.PI * 2f / 14f, sn = Mathf.Sin(a);
                        float hx = 16f * sn * sn * sn, hy = 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a);
                        Pts[i] = new Vector2(hx * r / 15f, py + (hy + 2.5f) * r / 15f);
                    }
                    B.DecalPoly(front, Pts, 14, lift);
                }
                else
                {
                    // Band around the chest.
                    Q.Clear();
                    for (int i = 0; i < 3; i++)
                    {
                        var ring = P.AtY(py - 0.03f * sc + i * 0.03f * sc);
                        Q.Add(ring.y, ring.rx + 0.002f, ring.rzF + 0.002f, ring.rzB + 0.002f, ring.n, ring.cx, ring.cz);
                    }
                    B.Paint(s.topTrimRow, 0.76f, 0.10f);
                    B.Loft(Q, lod.radTorso, 1, CapKind.None, CapKind.None);
                }
            }

            if (s.top == TopKind.DressTop)
            {
                // Sash at the waist.
                Q.Clear();
                for (int i = 0; i < 2; i++)
                {
                    var ring = P.AtY(T * 0.10f + i * 0.03f * sc);
                    Q.Add(ring.y, ring.rx + 0.004f, ring.rzF + 0.004f, ring.rzB + 0.004f, ring.n, ring.cx, ring.cz);
                }
                B.Paint(s.topTrimRow, 0.74f, 0.10f);
                B.Loft(Q, lod.radTorso, 1, CapKind.Flat, CapKind.Flat);
            }
            if (pack)
            {
                // Straps over the shoulders.
                B.Paint(s.bagTrimRow, 0.72f, 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x0 = side * b.shoulderHalf * 0.60f, x1 = side * b.chestRx * 0.78f;
                    B.DecalFacing(Vector3.forward);
                    B.DecalLine(front, new Vector2(x0, T - 0.03f * sc), new Vector2(x1, T * 0.3f), 0.024f * sc, lift + 0.002f, 6);
                    B.DecalFacing(Vector3.back);
                    B.DecalLine(back, new Vector2(-x0, T - 0.03f * sc), new Vector2(-x0, T * 0.62f), 0.024f * sc, lift + 0.002f, 3);
                }
                B.DecalFacing(Vector3.forward);
            }
            B.BindChain(Chest,Spine,Hips,waistY+b.shoulderY*.43f,b.shoulderY*.25f,waistY,.05f*sc);

            // Neck: from inside the shoulders to inside the skull.
            B.Paint(s.skinRow, 0.74f, 0.06f);
            Q.Clear();
            TorsoProfile(s, P);
            var under = P.AtY(T - 0.03f * sc);       // the base stays inside the garment, even on a child's thin chest
            Q.Clear();
            Q.Add(T - 0.03f * sc, b.neckR * 1.20f, Mathf.Min(b.neckR * 1.10f, under.rzF - 0.008f), Mathf.Min(b.neckR * 1.22f, under.rzB - 0.008f));
            Q.Add(T + b.neckLen * 0.10f, b.neckR * 1.05f, b.neckR * 1.00f, b.neckR * 1.08f);
            Q.Add(T + b.neckLen * 0.55f, b.neckR * 0.96f, b.neckR * 0.95f, b.neckR * 1.02f);
            Q.Add(T + b.neckLen + 0.05f * sc, b.neckR * 0.98f, b.neckR * 0.96f, b.neckR * 1.04f);
            B.Loft(Q, lod.radLimb, lod.sub, CapKind.None, CapKind.None);
            B.BindJoint(Head, Chest, waistY + T + b.neckLen * 0.35f, 0.03f * sc);

            if (collar)
            {
                // Collar: a band wrapped around the neck, open at the front, leaning outwards.
                int n = lod.fine ? 13 : 7;
                float r = b.neckR + 0.02f * sc + (s.top == TopKind.Blazer ? 0.004f : 0f);
                for (int i = 0; i < n; i++)
                {
                    float az = Mathf.Lerp(24f, 336f, i / (float)(n - 1)) * Mathf.Deg2Rad;
                    float frontness = Mathf.Pow(Mathf.Abs(Mathf.Cos(az * 0.5f)), 3f);
                    Path[i] = new Vector3(Mathf.Sin(az) * r, T + 0.014f * sc - 0.016f * sc * frontness, Mathf.Cos(az) * r * 1.02f);
                    Radii[i] = new Vector2(0.007f * sc, (0.019f + 0.012f * frontness) * sc);
                }
                B.Paint(s.top == TopKind.Blazer ? s.shirtRow : (s.outfit == OutfitKind.SchoolUniform ? s.topTrimRow : s.topRow), 0.8f, 0.08f);
                B.Tube(Path, Radii, n, Vector3.up, lod.fine ? 6 : 4, CapKind.Apex, CapKind.Apex, 2f, -28f);
            }
            else
            {
                // Ribbed crew neck.
                float rib = s.top == TopKind.Hoodie ? 0.012f : 0.004f;
                Q.Clear();
                float e = TopThickness(s.top) + 0.006f * sc + rib;
                Q.Add(T - 0.002f * sc, b.neckR * 1.22f + e, b.neckR * 1.15f + e, b.neckR * 1.22f + e);
                Q.Add(T + 0.008f * sc, b.neckR * 1.17f + e, b.neckR * 1.11f + e, b.neckR * 1.18f + e);
                Q.Add(T + 0.016f * sc, b.neckR * 1.08f + 0.006f * sc + rib * 0.6f, b.neckR * 1.03f + 0.006f * sc + rib * 0.6f, b.neckR * 1.10f + 0.006f * sc + rib * 0.6f);
                Q.Add(T + 0.020f * sc, b.neckR * 1.03f + 0.002f * sc, b.neckR * 0.99f + 0.002f * sc, b.neckR * 1.06f + 0.002f * sc);
                B.Paint(s.top == TopKind.Hoodie ? s.topRow : s.topTrimRow, 0.72f, 0.08f);
                B.Loft(Q, lod.radLimb, 1, CapKind.None, CapKind.Flat);
            }
            if (s.top == TopKind.Hoodie)
            {
                // Hood resting on the upper back.
                B.Paint(s.topRow, 0.7f, 0.12f);
                B.Push(new Vector3(0f, T - 0.016f * sc, -(b.chestRz * 0.62f + 0.03f * sc)), new Vector3(-24f, 0f, 0f));
                B.Ellipsoid(Vector3.zero, new Vector3(0.105f * sc, 0.05f * sc, 0.06f * sc), lod.radLimb, lod.fine ? 8 : 4);
                B.Pop();
            }
            if (pack)
            {
                float th = TopThickness(s.top);
                float bz = -(b.chestRz + th + 0.048f * sc), by = T * 0.47f;
                B.Paint(s.bagRow, 0.75f, 0.14f);
                B.RoundedBox(new Vector3(0f, by, bz), new Vector3(0.108f * sc, 0.135f * sc, 0.055f * sc), 5f, lod.fine ? 14 : 8, lod.fine ? 10 : 5);
                B.Paint(s.bagTrimRow, 0.75f, 0.14f);
                B.RoundedBox(new Vector3(0f, by - 0.045f * sc, bz - 0.05f * sc), new Vector3(0.075f * sc, 0.06f * sc, 0.022f * sc), 5f, lod.fine ? 12 : 6, lod.fine ? 6 : 4);
            }
            B.Pop();
            B.BindRigid(Chest);
        }

        // ------------------------------------------------------------------ arms and hands

        /// <summary>Bare arm from the wrist to the shoulder joint (y = 0 at the shoulder): forearm muscle, elbow, biceps, deltoid.</summary>
        static void ArmProfile(BodySpec b, LoftProfile p)
        {
            float U = b.upperArm, F = b.foreArm, a = b.armR, e = b.elbowR, w = b.wristR;
            p.Clear();
            p.Add(-U - F - 0.004f, w * 0.82f, w * 1.12f, w * 1.12f);
            p.Add(-U - F * 0.82f, w * 0.96f, w * 1.16f, w * 1.16f);
            p.Add(-U - F * 0.50f, Mathf.Lerp(w, e, 0.70f), Mathf.Lerp(w, e, 0.82f), Mathf.Lerp(w, e, 0.82f));
            p.Add(-U - F * 0.20f, e * 1.06f, e * 1.10f, e * 1.10f);
            p.Add(-U, e, e, e * 1.08f);
            p.Add(-U * 0.80f, e * 1.03f, e * 1.04f, e * 1.06f);
            p.Add(-U * 0.50f, Mathf.Lerp(e, a, 0.75f), Mathf.Lerp(e, a, 0.90f), Mathf.Lerp(e, a, 0.80f));
            p.Add(-U * 0.22f, a * 1.03f, a * 1.04f, a * 1.04f);
            // The top is a ball around the shoulder joint, so it stays round whichever way the arm swings.
            p.Add(0f, a * 1.02f, a * 1.06f, a * 1.06f);
            p.Add(a * 0.36f, a * 0.96f, a * 1.00f, a * 1.00f);
            p.Add(a * 0.64f, a * 0.77f, a * 0.80f, a * 0.80f, 2f, -a*.085f);
            p.Add(a * 0.82f, a * 0.48f, a * 0.50f, a * 0.50f, 2f, -a*.21f);
        }

        static void Arm(CharacterSpec s, int side, CarryKind carry)
        {
            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f, U = b.upperArm, F = b.foreArm, th = TopThickness(s.top);
            int arm = side < 0 ? ArmL : ArmR, fore = arm + 2;
            float shY = b.hipY + b.waistUp + b.shoulderY, elbowY = shY - U, bend = 0.05f * sc;
            // Built as a right arm and mirrored for the left one.
            B.Push(new Vector3(side * b.shoulderHalf, shY, 0f), Vector3.zero, new Vector3(side, 1f, 1f));
            ArmProfile(b, P);

            if (s.longSleeves)
            {
                Q.Clear();
                for (int i = 0; i < P.Count; i++)
                {
                    var k = P.Key(i);
                    float wrist = Mathf.Clamp01((-U - F * 0.6f - k.y) / (F * 0.4f));       // 1 at the cuff
                    float rz = Mathf.Max(k.rzF, k.rzB);
                    Q.Add(i == 0 ? k.y + 0.012f * sc : k.y, Mathf.Max(k.rx, rz * Mathf.Lerp(0.9f, 1f, wrist)) + th + 0.004f * wrist, rz + th + 0.004f * wrist, rz + th + 0.004f * wrist, 2f, k.cx);
                }
                B.Paint(s.topRow, 0.75f, 0.10f);
                B.Loft(Q, lod.radLimb, lod.sub, CapKind.Flat, CapKind.Apex, 0f, b.armR * 0.12f);
                // Cuff.
                var c = Q.Key(0);
                Q.Clear();
                Q.Add(c.y - 0.004f, c.rx + 0.004f, c.rzF + 0.004f);
                Q.Add(c.y + 0.026f * sc, c.rx + 0.005f, c.rzF + 0.005f);
                B.Paint(s.top == TopKind.Blazer ? s.shirtRow : s.topTrimRow, 0.76f, 0.10f);
                B.Loft(Q, lod.radLimb, 1, CapKind.Flat, CapKind.Flat);
            }
            else
            {
                B.Paint(s.skinRow, 0.75f, 0.08f);
                B.Loft(P, lod.radLimb, lod.sub, CapKind.None, CapKind.Apex, 0f, b.armR * 0.12f);
                // Short sleeve: a looser shell over the shoulder that ends in an open hem.
                float cut = U * (s.top == TopKind.DressTop ? 0.30f : 0.50f);
                Q.Clear();
                for (int i = -1; i < P.Count; i++)
                {
                    var k = i < 0 ? P.AtY(-cut) : P.Key(i);
                    if (i >= 0 && k.y <= -cut + 0.012f) continue;
                    float ease = th + Mathf.Lerp(0.009f, 0.002f, Mathf.Clamp01(1f + k.y / cut));
                    Q.Add(k.y, k.rx + ease, k.rzF + ease, k.rzB + ease, 2f, k.cx);
                }
                B.Paint(s.topRow, 0.75f, 0.10f);
                B.Loft(Q, lod.radLimb, lod.sub, CapKind.Flat, CapKind.Apex, 0f, b.armR * 0.12f);
                if (lod.fine && (s.top == TopKind.Polo || s.top == TopKind.TShirt))
                {
                    var h = Q.Key(0);
                    Q.Clear();
                    Q.Add(h.y - 0.001f, h.rx + 0.003f, h.rzF + 0.003f, h.rzB + 0.003f);
                    Q.Add(h.y + 0.016f, h.rx + 0.003f, h.rzF + 0.003f, h.rzB + 0.003f);
                    B.Paint(s.topTrimRow, 0.75f, 0.10f);
                    B.Loft(Q, lod.radLimb, 1, CapKind.Flat, CapKind.Flat);
                }
            }
            B.BindJoint(arm, fore, elbowY, bend);

            B.Push(new Vector3(0f, -U - F, 0f));
            int wristBone=side<0?WristL:WristR;
            Hand(s,wristBone,fore,elbowY-F);
            if (carry != CarryKind.None) Bag(s, carry);
            B.Pop();
            B.BindRigid(wristBone);
            B.Pop();
        }

        /// <summary>Right hand hanging from the wrist (origin): fingers towards -y, thumb towards +z, palm facing -x.</summary>
        static void Hand(CharacterSpec s,int wrist,int fore,float wristY)
        {
            var b = s.body; var lod = s.lod;
            float hw = b.handW, hl = b.hand, w = b.wristR, u = hl / 0.18f;
            B.Paint(s.skinRow, 0.75f, 0.08f);
            // Palm.
            Q.Clear();
            Q.Add(-hl * 0.50f, hw * 0.26f, hw * 0.98f, hw * 0.98f, 3.2f, -0.003f * u);
            Q.Add(-hl * 0.36f, hw * 0.33f, hw * 1.00f, hw * 0.98f, 3.0f, -0.002f * u);
            Q.Add(-hl * 0.16f, hw * 0.36f, hw * 0.92f, hw * 0.86f, 2.6f);
            Q.Add(0.010f, w * 0.82f, w * 1.10f, w * 1.10f, 2.2f);
            B.Loft(Q,lod.fine?12:6,lod.fine?2:1,CapKind.Apex,CapKind.None,hw*.10f);
            B.BindJoint(fore,wrist,wristY,w*.6f);

            // Straight bind pose. Each finger has a knuckle and an independently weighted bend.
            for(int f=0;f<4;f++)
            {
                float len=FingerLength(b,f), r=hw*(f==3?.20f:.235f);
                var basePoint=Knuckle(b,1,f);
                Path[0]=basePoint+Vector3.up*r;
                Path[1]=basePoint+Vector3.down*(len*.28f);
                Path[2]=basePoint+Vector3.down*(len*.51f);
                Path[3]=basePoint+Vector3.down*(len*.73f);
                Path[4]=basePoint+Vector3.down*(len*.96f);
                for(int k=0;k<5;k++) Radii[k]=new Vector2(r,r)*(1-.055f*k);
                B.Tube(Path,Radii,5,Vector3.forward,lod.fine?6:4,CapKind.None,CapKind.Apex);
                int first=wrist+1+2*f;
                B.BindChain(wrist,first,first+1,wristY+basePoint.y,r,
                    wristY+basePoint.y-len*.48f,len*.19f);
            }
            // Thumb.
            Path[0] = new Vector3(-0.002f * u, -hl * 0.08f, hw * 0.66f);
            Path[1] = new Vector3(-0.008f * u, -hl * 0.24f, hw * 1.20f);
            Path[2] = new Vector3(-0.016f * u, -hl * 0.40f, hw * 1.42f);
            Path[3] = new Vector3(-0.026f * u, -hl * 0.54f, hw * 1.44f);
            Radii[0] = new Vector2(hw * 0.32f, hw * 0.32f); Radii[1] = new Vector2(hw * 0.28f, hw * 0.28f);
            Radii[2] = new Vector2(hw * 0.25f, hw * 0.25f); Radii[3] = new Vector2(hw * 0.21f, hw * 0.21f);
            B.Tube(Path,Radii,4,Vector3.right,lod.fine?6:4,CapKind.Apex,CapKind.Apex);
            B.BindChain(wrist,wrist+9,wrist+10,wristY-hl*.12f,hl*.08f,wristY-hl*.36f,hl*.08f);
        }

        /// <summary>Bag held in the hand, in wrist space.</summary>
        static void Bag(CharacterSpec s, CarryKind carry)
        {
            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f, hl = b.hand;
            if (carry == CarryKind.Briefcase)
            {
                float top = -hl * 0.78f - 0.035f * sc;
                Path[0] = new Vector3(-0.012f, top, -0.04f * sc); Path[1] = new Vector3(-0.012f, top + 0.034f * sc, -0.028f * sc);
                Path[2] = new Vector3(-0.012f, top + 0.034f * sc, 0.028f * sc); Path[3] = new Vector3(-0.012f, top, 0.04f * sc);
                for (int i = 0; i < 4; i++) Radii[i] = new Vector2(0.006f * sc, 0.006f * sc);
                B.Paint(s.darkRow, 0.7f, 0.10f);
                B.Tube(Path, Radii, 4, Vector3.right, 6, CapKind.Flat, CapKind.Flat);
                B.Paint(s.bagRow, 0.75f, 0.14f);
                B.RoundedBox(new Vector3(-0.012f, top - 0.105f * sc, 0f), new Vector3(0.036f * sc, 0.11f * sc, 0.165f * sc), 7f, lod.fine ? 14 : 8, lod.fine ? 10 : 5);
                B.Paint(s.metalRow, 0.8f, 0.10f);
                B.RoundedBox(new Vector3(0.024f * sc, top - 0.03f * sc, 0f), new Vector3(0.005f, 0.012f * sc, 0.02f * sc), 5f, 6, 4);
            }
            else if (carry == CarryKind.Handbag)
            {
                float grip = -hl * 0.76f, top = grip - 0.12f * sc;
                for (int k = -1; k <= 1; k += 2)
                {
                    Path[0] = new Vector3(-0.012f, top, k * 0.06f * sc); Path[1] = new Vector3(-0.012f, top + 0.07f * sc, k * 0.045f * sc); Path[2] = new Vector3(-0.012f, grip + 0.004f, k * 0.004f);
                    for (int i = 0; i < 3; i++) Radii[i] = new Vector2(0.005f * sc, 0.005f * sc);
                    B.Paint(s.bagTrimRow, 0.72f, 0.10f);
                    B.Tube(Path, Radii, 3, Vector3.right, 6, CapKind.Flat, CapKind.Apex);
                }
                B.Paint(s.bagRow, 0.75f, 0.14f);
                B.RoundedBox(new Vector3(-0.012f, top - 0.07f * sc, 0f), new Vector3(0.04f * sc, 0.078f * sc, 0.105f * sc), 4.5f, lod.fine ? 14 : 8, lod.fine ? 10 : 5);
                B.Paint(s.metalRow, 0.8f, 0.10f);
                B.RoundedBox(new Vector3(0.028f * sc, top - 0.03f * sc, 0f), new Vector3(0.005f, 0.01f * sc, 0.014f * sc), 5f, 6, 4);
            }
        }
    }
}
