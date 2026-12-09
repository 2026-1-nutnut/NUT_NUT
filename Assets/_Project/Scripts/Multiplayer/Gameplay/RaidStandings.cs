using System.Collections.Generic;

namespace NutNut.Multiplayer
{
    internal readonly struct RaidStandings
    {
        public int ExtractedValue { get; }
        public int SquirrelsInside { get; }

        private RaidStandings(int extractedValue, int squirrelsInside)
        {
            ExtractedValue = extractedValue;
            SquirrelsInside = squirrelsInside;
        }

        public static RaidStandings From(IEnumerable<RaidParticipant> players)
        {
            int extractedValue = 0;
            int squirrelsInside = 0;
            foreach (var player in players)
            {
                extractedValue += player.ExtractedValue;
                if (player.IsSquirrelInside) squirrelsInside++;
            }
            return new RaidStandings(extractedValue, squirrelsInside);
        }
    }
}
