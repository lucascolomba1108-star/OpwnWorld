using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Turns a tap into "walk there, then show what can be done": automatic navigation to the door, object or person,
    /// followed by the contextual panel built from the simulation's interaction providers.
    /// </summary>
    public class InteractionController
    {
        readonly GameController game;
        GameObject marker;


        public InteractionController(GameController game) { this.game = game; }

        Simulation Sim => game.Sim;

        public void CancelWalk()
        {
            game.Player.Stop();
            game.Npcs.Engage(null);
            game.UI.HideInteraction();
            if (marker != null) marker.SetActive(false);
        }

        public void ActHere()
        {
            if (game.InputBlocked || game.Player == null) return;
            if (game.Player.IsMoving) { CancelWalk(); return; }
            string id = game.Player.CurrentPlaceId;
            if (!string.IsNullOrEmpty(id)) Open(InteractionTarget.Place(id));
        }

        public void Context(Interactable target, Vector3 point)
        {
            CancelWalk();
            var rows = new List<SheetRow>();
            string title = "Neste ponto";
            if (target != null)
            {
                if (target.kind == InteractableKind.Place || target.kind == InteractableKind.Object)
                    title = Sim.content.PlaceName(target.placeId);
                else if (target.kind == InteractableKind.Npc)
                    title = Sim.GetCharacter(target.npcId)?.FullName ?? "Pessoa";
                rows.Add(new SheetRow("Ir e interagir", "Ver as opções ao chegar", () =>
                {
                    game.UI.HideInteraction();
                    if (target != null) TapInteractable(target, point);
                }, true, IconId.Chevron));
            }
            var destination = target != null && target.kind == InteractableKind.Place ? target.focusPoint : point;
            rows.Add(new SheetRow("Caminhar até aqui", "Sem abrir o menu", () => TapGround(destination), true, IconId.Person));
            rows.Add(new SheetRow("Ver mapa", "Escolher outro destino", game.UI.OpenMap, true, IconId.Map));
            game.UI.ShowContext(point,title,rows);
        }

        public void TapGround(Vector3 point)
        {
            CancelWalk();
            int x = Mathf.FloorToInt(point.x), z = Mathf.FloorToInt(point.z);
            float tx = point.x, tz = point.z;
            if (!Sim.world.grid.Walkable(x, z))
            {
                if (!Sim.world.grid.NearestWalkable(ref x, ref z, 4)) { game.UI.Toast("Toque numa rua ou calçada próxima."); return; }
                tx = x + 0.5f; tz = z + 0.5f;
            }
            else { tx = x + 0.5f; tz = z + 0.5f; }
            if (game.Player.MoveTo(tx, tz)) ShowMarker(tx, tz);
            else game.UI.Toast("Não há caminho até esse ponto.");
        }

        public void TapInteractable(Interactable it, Vector3 hitPoint)
        {
            CancelWalk();
            switch (it.kind)
            {
                case InteractableKind.Npc: GoToNpc(it); break;
                case InteractableKind.Object: GoToObject(it, hitPoint); break;
                case InteractableKind.Street: GoToStreet(it); break;
                default:
                    if(ArenaLayout.Index(it.placeId)>=0)
                    {
                        var gate=it.focusPoint;
                        string venue=it.placeId;
                        game.Npcs.Engage(null);
                        if(game.Player.MoveTo(gate.x,gate.z,()=>Open(InteractionTarget.Place(venue))))
                            ShowMarker(gate.x,gate.z);
                        else GoToPlace(venue);
                    }
                    else GoToPlace(it.placeId);
                    break;
            }
        }

        /// <summary>Also used by the map: walk to a place and open its panel on arrival. Places of another city go by coach.</summary>
        public void GoToPlace(string placeId)
        {
            if (!Sim.world.IsOnMap(placeId)) { GoByBus(placeId); return; }
            game.Npcs.Engage(null);
            var target = InteractionTarget.Place(placeId);
            if (game.Player.CurrentPlaceId == placeId && Sim.world.Building(placeId) != null) { Open(target); return; }
            var entry = Sim.world.Entry(placeId);
            if (Sim.world.Building(placeId) == null)
            {
                // Open areas (plaza, bus stop): head for their main object when there is one.
                var objs = Sim.world.ObjectsIn(placeId);
                if (objs.Count > 0) entry = new NavPoint(objs[0].standX, objs[0].standZ);
            }
            if (!game.Player.MoveTo(entry.x, entry.z, () => Open(target))) game.UI.Toast("Não há caminho até lá.");
            else ShowMarker(entry.x, entry.z);
        }

        /// <summary>Somewhere far, or another city, with the player's own vehicle: arrival at the door.</summary>
        public void GoByVehicle(string placeId, bool manual = false)
        {
            game.Npcs.Engage(null);
            if (Sim.world.DistrictOf(placeId) == Sim.world.DistrictId && Sim.travel.CellsTo(placeId) <= TravelSystem.NearCells) { GoToPlace(placeId); return; }
            if (Sim.travel.Vehicle == null) { GoByBus(placeId); return; }
            game.RunAction(new InteractionOption {
                id = manual ? "drive_car" : "", label = "A caminho, " + Sim.travel.ModeLabel,
                execute = () => Sim.travel.Drive(placeId)
            }, null, result =>
            {
                if (result.success && !game.InputBlocked && Sim.world.IsOnMap(placeId)) GoToPlace(placeId);
            });
        }

        /// <summary>
        /// Somewhere far in this city: walk to the nearest stop, ride to the stop closest to the place and walk the rest.
        /// When both are the same stop, or the fare cannot be paid, the whole way is walked.
        /// </summary>
        void GoByCityBus(string placeId)
        {
            var pos = game.Player.transform.position;
            var door = Sim.world.Entry(placeId);
            string from = Sim.world.NearestStop(pos.x, pos.z), to = Sim.world.NearestStop(door.x, door.z);
            double fare = Sim.travel.Fare;
            if (from == to || Sim.PlayerMoney < fare) { GoToPlace(placeId); return; }
            var stop = Sim.world.Entry(from);
            void Board()
            {
                game.RunAction("No ônibus", () => Sim.travel.RideToStop(to), result =>
                {
                    if (result.success && !game.InputBlocked) GoToPlace(placeId);
                });
            }
            float dx = pos.x - stop.x, dz = pos.z - stop.z;
            if (dx * dx + dz * dz < 2.5f) { Board(); return; }
            if (!game.Player.MoveTo(stop.x, stop.z, Board)) game.UI.Toast("Não há caminho até o ponto de ônibus.");
            else
            {
                ShowMarker(stop.x, stop.z);
                game.UI.Toast("Indo até o ponto de ônibus para ir a " + Sim.content.PlaceName(placeId) + ".");
            }
        }

        public void GoByBus(string placeId) => GoFar(placeId, false);

        /// <summary>Another city by air: across town to the airport, the flight, and the rest on foot.</summary>
        public void GoByPlane(string placeId) => GoFar(placeId, true);

        /// <summary>
        /// A place far in this city goes by city bus; a place in another city by coach (or by plane): fare and time, then
        /// the walk to the place. Places that are on no map are reached from the bus stop's own panel, so the player is
        /// taken there.
        /// </summary>
        void GoFar(string placeId, bool plane)
        {
            game.Npcs.Engage(null);
            string district = Sim.world.DistrictOf(placeId);
            string stopId = Sim.world.layout.busStop;
            if (district == Sim.world.DistrictId) { GoByCityBus(placeId); return; }
            if (district == null)
            {
                if (placeId == stopId || !Sim.world.IsOnMap(stopId)) { game.UI.Toast("Não há caminho até lá."); return; }
                game.UI.Toast("Esse lugar fica fora do mapa: escolha o destino no ponto de ônibus.");
                GoToPlace(stopId);
                return;
            }
            // Another city: the simulation takes the player across town to the terminal (or the airport), then on the
            // coach (or the plane). On arrival the other city is already built: the trip ends on foot.
            double fare = plane ? Sim.travel.FlightFare : Sim.travel.CoachFare;
            if (Sim.PlayerMoney < fare) { game.UI.Toast("Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + ")."); return; }
            game.RunAction(plane ? "Voando" : "Na estrada", () => plane ? Sim.travel.Fly(district) : Sim.travel.Ride(district), result =>
            {
                if (result.success && !game.InputBlocked && Sim.world.IsOnMap(placeId)) GoToPlace(placeId);
            });
        }

        /// <summary>A street encounter: walk next to it, face it and open its event.</summary>
        void GoToStreet(Interactable it)
        {
            game.Npcs.Engage(null);
            int index = it.streetIndex;
            Vector3 stand = it.focusPoint, center = it.transform.position;
            void Arrive()
            {
                var dir = center - game.Player.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f) game.Player.Model.Face(dir.normalized);
                game.Street.Open(index);
            }
            var pos = game.Player.transform.position;
            float dx = pos.x - stand.x, dz = pos.z - stand.z;
            if (dx * dx + dz * dz < 1.2f) { Arrive(); return; }
            if (!game.Player.MoveTo(stand.x, stand.z, Arrive)) game.UI.Toast("Não há caminho até lá.");
            else ShowMarker(stand.x, stand.z);
        }

        void GoToObject(Interactable it, Vector3 hitPoint)
        {
            game.Npcs.Engage(null);
            if (it.objectType == "farm_plot")
            {
                var stand = it.focusPoint;
                var plot = InteractionTarget.Object(it.placeId, it.objectType,it.objectId);
                if (game.Player.MoveTo(stand.x, stand.z, () => {
                    game.Player.Model.Face(Vector3.back);
                    Open(plot);
                })) ShowMarker(stand.x, stand.z);
                else game.UI.Toast("Sem caminho até o lote. Use a entrada do celeiro.");
                return;
            }
            PlacedObject best = null;
            float bestDist = float.MaxValue;
            Vector3 reference = it.transform.position;
            foreach (var o in Sim.world.objects)
            {
                if (o.placeId != it.placeId || o.type != it.objectType) continue;
                if (!string.IsNullOrEmpty(it.objectId) && o.id == it.objectId) { best = o; break; }
                float dx = o.CenterX - reference.x, dz = o.CenterZ - reference.z;
                float d = dx * dx + dz * dz;
                if (d < bestDist) { bestDist = d; best = o; }
            }
            if (best == null) { GoToPlace(it.placeId); return; }
            var target = InteractionTarget.Object(best.placeId, best.type, best.owner, best.x, best.z);
            var obj = best;
            if (!game.Player.MoveTo(best.standX, best.standZ, () =>
                {
                    var dir = new Vector3(obj.CenterX - game.Player.transform.position.x, 0f, obj.CenterZ - game.Player.transform.position.z);
                    if (dir.sqrMagnitude > 0.01f) game.Player.Model.Face(dir.normalized);
                    Open(target);
                }))
                game.UI.Toast("Não há caminho até lá.");
            else ShowMarker(best.standX, best.standZ);
        }

        void GoToNpc(Interactable it)
        {
            var avatar = game.Npcs.AvatarOf(it.npcId);
            if (avatar == null) return;
            game.Npcs.Engage(it.npcId);
            Vector3 npcPos = avatar.position;
            Vector3 toPlayer = game.Player.transform.position - npcPos;
            toPlayer.y = 0f;
            Vector3 stand = npcPos + (toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : Vector3.back) * 1.0f;
            int x = Mathf.FloorToInt(stand.x), z = Mathf.FloorToInt(stand.z);
            if (!Sim.world.grid.NearestWalkable(ref x, ref z, 2)) { x = Mathf.FloorToInt(npcPos.x); z = Mathf.FloorToInt(npcPos.z); }
            string npcId = it.npcId;
            string placeId = Sim.world.PlaceAt(npcPos.x, npcPos.z) ?? "";
            void Arrived()
            {
                var a = game.Npcs.AvatarOf(npcId);
                if (a != null)
                {
                    Vector3 dir = a.position - game.Player.transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f) game.Player.Model.Face(dir.normalized);
                    game.Npcs.Engage(npcId);
                }
                Open(InteractionTarget.Npc(npcId, placeId));
            }
            if ((game.Player.transform.position - npcPos).sqrMagnitude < 2.6f) { Arrived(); return; }
            if (!game.Player.MoveTo(x + 0.5f, z + 0.5f, Arrived)) { game.Npcs.Engage(null); game.UI.Toast("Não há caminho até lá."); }
            else ShowMarker(x + 0.5f, z + 0.5f);
        }

        void Open(InteractionTarget target)
        {
            var source = target; // Keep the physical anchor when falling back to place actions.
            var options = Sim.interactions.GetOptions(target);
            if(target.kind==TargetKind.Object) options.RemoveAll(o=>!o.Available);
            // An object with nothing specific to offer falls back to its place.
            if (options.Count == 0 && target.kind == TargetKind.Object)
            {
                target = InteractionTarget.Place(target.placeId);
                options = Sim.interactions.GetOptions(target);
            }
            else if (target.kind == TargetKind.Object && options.TrueForAll(o => o.instant))
            {
                // Only "move it" to offer: show what the place offers too, with the piece's own entries at the end.
                var own = options;
                options = Sim.interactions.GetOptions(InteractionTarget.Place(target.placeId));
                options.AddRange(own);
            }
            if (options.Count == 0) { game.Npcs.Engage(null); game.UI.Toast("Nada para fazer aqui agora."); return; }
            game.UI.ShowInteraction(target, options, source);
        }

        void ShowMarker(float x, float z)
        {
            if (marker == null)
            {
                marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = "TapMarker";
                Object.Destroy(marker.GetComponent<Collider>());
                marker.transform.localScale = new Vector3(0.5f, 0.01f, 0.5f);
                var r = marker.GetComponent<Renderer>();
                r.sharedMaterial = MaterialCache.Get(new Color(1f, 1f, 1f, 1f));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            marker.transform.position = new Vector3(x, (PathMover.Ground?.Invoke(x, z) ?? 0f) + 0.08f, z);
            marker.SetActive(true);
        }

        /// <summary>Called every frame by the controller: pulses the marker until arrival.</summary>
        public void Tick()
        {
            if (marker == null || !marker.activeSelf) return;
            if (game.Player == null || !game.Player.IsMoving) { marker.SetActive(false); return; }
            float s = 0.35f + 0.2f * Mathf.PingPong(Time.time * 1.5f, 1f);
            marker.transform.localScale = new Vector3(s, 0.01f, s);
        }
    }
}
