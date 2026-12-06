namespace SeneaLHudLayout
{
    /// <summary>Pack-authored Skills / Prestige confirmation copy for SeneaL Ask dialogs.</summary>
    static class SkillsConfirmMessages
    {
        internal static string PrestigeBody(int nextRank)
        {
            return "Prestige to rank " + nextRank + "?\n\n" +
                   "You will:\n" +
                   "• Reset your Player Level to 0.\n" +
                   "• Reset your Active Skill Points, and earn points again as you level.\n" +
                   "• Reset your Talent Tree to 0.\n\n" +
                   "Cost:\n" +
                   "• 1 Trophy: Fader\n\n" +
                   "Each Prestige rank adds +3 bonus attribute points on every 10-level milestone when you climb back to 100.\n\n" +
                   "This cannot be undone. Continue?";
        }

        internal static string RebirthBody(int levelCost, int coinCost)
        {
            string levels = levelCost + (levelCost == 1 ? " Level" : " Levels");
            string coins = coinCost + " Coins";

            return "Rebirth?\n\n" +
                   "You will:\n" +
                   "• Refund all spent Active Skill Points.\n" +
                   "• Reset your Talent Tree (points refund; Haldor shard caps stay).\n" +
                   "• Keep your Prestige Rank (if you have one).\n\n" +
                   "Cost:\n" +
                   "• " + levels + "\n" +
                   "• " + coins + "\n\n" +
                   "This cannot be undone. Continue?";
        }
    }
}