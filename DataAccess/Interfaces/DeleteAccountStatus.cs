namespace DataAccess.Interfaces;

public enum DeleteAccountStatus
{
    Deleted,

    /// <summary>The user owns a fridge that other people still use. Nothing was changed.</summary>
    OwnsSharedFridge,
}
