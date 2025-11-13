
using backend.db.Models.TransferWithClubLogos;

namespace backend.db.Models.TransferHistoryResponse
{
    
    /// <summary>
    /// Response object for player transfer history with enriched club data
    /// </summary>
    public class TransferHistoryResponseModel
    {
        public int PlayerId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public List<TransferWithClubLogosModel> Transfers { get; set; } = new List<TransferWithClubLogosModel>();
    }
}