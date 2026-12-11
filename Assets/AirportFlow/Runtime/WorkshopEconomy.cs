using System;

namespace AirportFlow
{
    [Serializable]
    internal sealed class WorkshopSlot
    {
        public bool occupied;
        public AirportBlueprint airport;
    }

    [Serializable]
    internal sealed class WorkshopEconomy
    {
        public int version = 1;
        public int credits;
        public int[] clearedStages = new int[WorldAirports.Selectable.Length];
        public WorkshopSlot[] slots = new WorkshopSlot[AirportBlueprint.SlotCount];

        public WorkshopEconomy()
        {
            for (int i = 0; i < slots.Length; i++) slots[i] = new WorkshopSlot();
        }

        internal static int FirstClearReward(int stage) => AirportCampaign.Difficulty(stage) switch
        {
            AirportDifficulty.Relaxed => 12,
            AirportDifficulty.Standard => 18,
            _ => 25
        };

        internal bool AddNewAirports()
        {
            if (clearedStages?.Length != WorldAirports.OriginalAirportCount || version != 1) return false;
            Array.Resize(ref clearedStages, WorldAirports.Selectable.Length);
            return true;
        }

        internal int Cleared(AirportSite site)
        {
            int index = Array.IndexOf(WorldAirports.Selectable, site);
            return index >= 0 ? clearedStages[index] : 0;
        }

        internal AirportBlueprint AirportAt(int slot) => slots[slot].occupied ? slots[slot].airport : null;

        internal bool IsValid()
        {
            if (version != 1 || credits < 0 || clearedStages == null || clearedStages.Length != WorldAirports.Selectable.Length ||
                slots == null || slots.Length != AirportBlueprint.SlotCount) return false;
            int earned = 0;
            foreach (int cleared in clearedStages)
            {
                if (cleared < 0 || cleared > AirportModel.StageCount) return false;
                for (int stage = 1; stage <= cleared; stage++) earned += FirstClearReward(stage);
            }
            if (credits > earned) return false;
            foreach (var slot in slots)
                if (slot == null || (slot.occupied && (slot.airport == null || !slot.airport.IsValid() || slot.airport.layout.budget != 0)))
                    return false;
            return true;
        }

        internal bool ImportProgress(AirportSite site, int stages)
        {
            int index = Array.IndexOf(WorldAirports.Selectable, site);
            if (index < 0) return false;
            stages = AirportCampaign.ClearCount(stages);
            if (stages <= clearedStages[index]) return false;
            for (int stage = clearedStages[index] + 1; stage <= stages; stage++)
                credits += FirstClearReward(stage);
            clearedStages[index] = stages;
            return true;
        }

        // Returns -1 when the clear and its award could not be saved together.
        internal int RecordClear(AirportModel airport, Func<bool> save)
        {
            int index = Array.IndexOf(WorldAirports.Selectable, airport.Data.site);
            if (index < 0) return 0;
            int previous = clearedStages[index];
            int cleared = AirportCampaign.RecordClear(previous, airport);
            if (cleared == previous) return 0;

            int reward = FirstClearReward(cleared);
            credits += reward;
            clearedStages[index] = cleared;
            if (save()) return reward;
            credits -= reward;
            clearedStages[index] = previous;
            return -1;
        }

        internal bool StoreAirport(int slot, AirportBlueprint blueprint, int remainingCredits, Func<bool> save)
        {
            if (remainingCredits < 0 || remainingCredits > credits || !blueprint.IsValid() || blueprint.layout.budget != 0) return false;
            var previousSlot = slots[slot];
            int previousCredits = credits;
            slots[slot] = new WorkshopSlot { occupied = true, airport = blueprint };
            credits = remainingCredits;
            if (save()) return true;
            slots[slot] = previousSlot;
            credits = previousCredits;
            return false;
        }
    }
}
