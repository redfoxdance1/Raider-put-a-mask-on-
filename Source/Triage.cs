using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Triage
{
    internal static class PatientCare
    {
        internal static bool Eligible(Pawn doctor, Pawn patient, bool ordered = false)
        {
            return patient != null && patient != doctor && patient.Spawned && !patient.Dead
                && patient.Map == doctor.Map && patient.RaceProps.Humanlike
                && (patient.IsColonist || (ordered && patient.Downed))
                && (!patient.InMentalState || (ordered && patient.Downed))
                && (patient.Downed || patient.InBed()) && (ordered || !patient.IsForbidden(doctor))
                && (!(patient.IsColonist || patient.IsPrisonerOfColony) || patient.playerSettings?.medCare != MedicalCareCategory.NoCare)
                && doctor.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);
        }

        internal static bool Bleeding(Hediff wound)
        {
            return wound != null && wound.BleedRate > 0f && wound.TendableNow();
        }

        internal static Hediff NextWound(Pawn doctor, Pawn patient, bool ordered = false)
        {
            Hediff worst = null;
            var claimed = new HashSet<Hediff>();
            bool primaryTending = false;
            foreach (Pawn other in patient.Map.mapPawns.AllPawnsSpawned)
            {
                if (other == doctor || other.CurJob == null || other.CurJob.targetA.Thing != patient)
                    continue;
                var helper = other.jobs.curDriver as JobDriver_Bandage;
                if (helper != null && helper.Wound != null)
                    claimed.Add(helper.Wound);
                if (other.CurJob.def == JobDefOf.TendPatient)
                    primaryTending = true;
            }

            var wounds = patient.health.hediffSet.hediffs;
            if (primaryTending)
            {
                foreach (var wound in wounds)
                    if (Bleeding(wound) && (worst == null || wound.BleedRate > worst.BleedRate))
                        worst = wound;
            }

            Hediff best = null;
            foreach (var wound in wounds)
            {
                if (wound == worst || claimed.Contains(wound) || !Bleeding(wound))
                    continue;
                if (best == null || wound.BleedRate > best.BleedRate)
                    best = wound;
            }
            return best ?? (ordered && worst != null && !claimed.Contains(worst) ? worst : null);
        }
    }

    public sealed class FloatMenuOptionProvider_Triage : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;
        protected override bool Undrafted => true;
        protected override bool Multiselect => false;

        protected override FloatMenuOption GetSingleOptionFor(Pawn patient, FloatMenuContext context)
        {
            Pawn doctor = context.FirstSelectedPawn;
            if (doctor == patient || !patient.RaceProps.Humanlike || patient.Dead
                || !(patient.Downed || (patient.IsColonist && patient.InBed())))
                return null;

            const string label = "Triage!";
            if (doctor.WorkTypeIsDisabled(WorkTypeDefOf.Doctor))
                return new FloatMenuOption(label + " (incapable of doctoring)", null);
            if (!doctor.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
                return new FloatMenuOption(label + " (cannot manipulate)", null);
            if (!PatientCare.Eligible(doctor, patient, true))
                return new FloatMenuOption(label + " (patient unavailable for care)", null);
            if (PatientCare.NextWound(doctor, patient, true) == null)
                return new FloatMenuOption(label + " (no unassigned bleeding wound)", null);
            if (!doctor.CanReach(patient, PathEndMode.Touch, Danger.Deadly))
                return new FloatMenuOption(label + " (no path)", null);

            return new FloatMenuOption(label, () =>
            {
                bool available = Supplies.InPack(doctor, patient) != null || Supplies.OnMap(doctor, patient) != null;
                var options = new List<FloatMenuOption>
                {
                    available ? new FloatMenuOption("Treat with medicine", () => Order(doctor, patient, true))
                        : new FloatMenuOption("Treat with medicine (no permitted medicine available)", null),
                    new FloatMenuOption("Treat without medicine", () => Order(doctor, patient, false))
                };
                Find.WindowStack.Add(new FloatMenu(options));
            });
        }

        private static void Order(Pawn doctor, Pawn patient, bool medicine)
        {
            string name = medicine ? "Triage_BandageWithMedicine" : "Triage_Bandage";
            Job order = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(name), patient);
            order.playerForced = true;
            doctor.jobs.TryTakeOrderedJob(order);
        }
    }

    internal static class Supplies
    {
        internal static bool Permitted(Thing item, Pawn patient)
        {
            var care = patient.playerSettings?.medCare ?? MedicalCareCategory.Best;
            return item is Medicine && !item.Destroyed && care.AllowsMedicine(item.def);
        }

        internal static Medicine InPack(Pawn doctor, Pawn patient)
        {
            Medicine best = null;
            if (doctor.inventory == null) return null;
            foreach (var item in doctor.inventory.innerContainer)
                if (Permitted(item, patient) && (best == null || item.GetStatValue(StatDefOf.MedicalPotency)
                    > best.GetStatValue(StatDefOf.MedicalPotency)))
                    best = (Medicine)item;
            return best;
        }

        internal static Medicine OnMap(Pawn doctor, Pawn patient)
        {
            return GenClosest.ClosestThingReachable(doctor.Position, doctor.Map,
                ThingRequest.ForGroup(ThingRequestGroup.Medicine), PathEndMode.ClosestTouch,
                TraverseParms.For(doctor), validator: t => Permitted(t, patient)
                    && !t.IsForbidden(doctor) && doctor.CanReserve(t, 10, 1)) as Medicine;
        }
    }

    public sealed class WorkGiver_Bandage : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForGroup(ThingRequestGroup.Pawn);
        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn doctor)
        {
            return doctor.Map.mapPawns.FreeColonistsSpawned;
        }

        public override bool HasJobOnThing(Pawn doctor, Thing target, bool forced = false)
        {
            var patient = target as Pawn;
            return PatientCare.Eligible(doctor, patient) && patient.health.hediffSet.BleedRateTotal > 0f
                && PatientCare.NextWound(doctor, patient) != null
                && doctor.CanReach(patient, PathEndMode.Touch, doctor.NormalMaxDanger());
        }

        public override Job JobOnThing(Pawn doctor, Thing target, bool forced = false)
        {
            return JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("Triage_Bandage"), target);
        }
    }

    public sealed class JobDriver_Medicated : JobDriver_Bandage
    {
        protected override bool UsesMedicine => true;
    }

    public class JobDriver_Bandage : JobDriver
    {
        protected virtual bool UsesMedicine => false;
        internal Hediff Wound;
        private bool WoundOpen => PatientCare.Bleeding(Wound) && Patient.health.hediffSet.hediffs.Contains(Wound);

        private void SelectNext()
        {
            Wound = PatientCare.NextWound(pawn, Patient, job.playerForced);
            if (Wound == null) EndJobWith(JobCondition.Succeeded);
        }

        private void OutOfMedicine()
        {
            Messages.Message(pawn.LabelShort + " has no permitted medicine available for " + Patient.LabelShort + ".",
                pawn, MessageTypeDefOf.NeutralEvent, false);
            EndJobWith(JobCondition.Incompletable);
        }
        private int duration;
        private Pawn Patient => (Pawn)job.targetA.Thing;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref Wound, "triageWound");
            Scribe_Values.Look(ref duration, "triageDuration");
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            // Recheck when starting: another helper may have claimed a wound since scanning.
            if (!PatientCare.Eligible(pawn, Patient, job.playerForced))
                return false;
            Wound = PatientCare.NextWound(pawn, Patient, job.playerForced);
            return Wound != null;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => !PatientCare.Eligible(pawn, Patient, job.playerForced));
            var approach = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            var start = approach;
            if (UsesMedicine)
            {
                var supply = ToilMaker.MakeToil();
                start = supply;
                supply.defaultCompleteMode = ToilCompleteMode.Instant;
                supply.initAction = () =>
                {
                    if (!WoundOpen) SelectNext();
                    if (Wound == null) return;
                    if (Supplies.InPack(pawn, Patient) != null)
                    {
                        JumpToToil(approach);
                        return;
                    }
                    var stack = Supplies.OnMap(pawn, Patient);
                    if (stack == null || !pawn.Reserve(stack, job, 10, 1))
                    {
                        OutOfMedicine();
                        return;
                    }
                    job.SetTarget(TargetIndex.B, stack);
                };
                yield return supply;
                var fetch = Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch);
                fetch.FailOnDespawnedNullOrForbidden(TargetIndex.B);
                yield return fetch;
                var collect = ToilMaker.MakeToil();
                collect.defaultCompleteMode = ToilCompleteMode.Instant;
                collect.initAction = () =>
                {
                    Thing stack = job.targetB.Thing;
                    if (stack == null || !stack.Spawned || !Supplies.Permitted(stack, Patient)
                        || !pawn.CanReachImmediate(stack, PathEndMode.ClosestTouch))
                    {
                        JumpToToil(supply);
                        return;
                    }
                    pawn.Map.reservationManager.Release(stack, pawn, job);
                    Thing dose = stack.SplitOff(1);
                    if (dose.Spawned) dose.DeSpawn();
                    if (!pawn.inventory.innerContainer.TryAdd(dose))
                    {
                        GenPlace.TryPlaceThing(dose, pawn.Position, pawn.Map, ThingPlaceMode.Near);
                        EndJobWith(JobCondition.Incompletable);
                    }
                };
                yield return collect;
            }
            yield return approach;

            var bandage = ToilMaker.MakeToil();
            bandage.initAction = () =>
            {
                if (!WoundOpen) SelectNext();
                if (Wound == null) return;
                float speed = Math.Max(0.05f, pawn.GetStatValue(StatDefOf.MedicalTendSpeed));
                duration = Math.Max(1, (int)Math.Ceiling(600f / speed));
                ticksLeftThisToil = duration;
            };
            bandage.defaultCompleteMode = ToilCompleteMode.Delay;
            bandage.handlingFacing = true;
            bandage.tickAction = () =>
            {
                if (!WoundOpen) JumpToToil(bandage);
                else pawn.rotationTracker.FaceTarget(Patient);
            };
            bandage.FailOnCannotTouch(TargetIndex.A, PathEndMode.Touch);
            bandage.WithProgressBar(TargetIndex.A, () => 1f - ticksLeftThisToil / (float)Math.Max(1, duration));
            yield return bandage;

            var finish = ToilMaker.MakeToil();
            finish.initAction = () =>
            {
                if (!WoundOpen) return;
                Medicine dose = UsesMedicine ? Supplies.InPack(pawn, Patient) : null;
                if (UsesMedicine && dose == null) return;
                float quality = TendUtility.CalculateBaseTendQuality(pawn, Patient, dose?.def);
                float cap = dose == null ? 0.7f : dose.GetStatValue(StatDefOf.MedicalQualityMax);
                Wound.Tended(quality, cap);
                if (dose != null) dose.SplitOff(1).Destroy();
                pawn.skills?.Learn(SkillDefOf.Medicine, 50f);
            };
            finish.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return finish;
            var repeat = ToilMaker.MakeToil();
            repeat.defaultCompleteMode = ToilCompleteMode.Instant;
            repeat.initAction = () =>
            {
                SelectNext();
                if (Wound != null) JumpToToil(start);
            };
            yield return repeat;
        }
    }
}
