namespace Shared.Models.External.Bot
{
    public class BotHistoryDto
    {
        public long GameId { get; set; }
        public DateTime PlayedAt { get; set; }
        public bool Won { get; set; }
        public int ProfileVersion { get; set; }
        public List<BotChangeDto> Changes { get; set; } = [];
    }

    public class BotChangeDto
    {
        public string Key { get; set; } = null!;
        public string Label { get; set; } = null!;
        public int From { get; set; }
        public int To { get; set; }
    }
}
