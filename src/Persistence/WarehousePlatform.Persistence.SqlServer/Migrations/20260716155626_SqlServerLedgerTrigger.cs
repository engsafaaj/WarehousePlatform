using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WarehousePlatform.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class SqlServerLedgerTrigger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Enforce ledger immutability at the database level (SQL Server equivalent of the
            // PostgreSQL trg_inventory_transactions_immutable trigger — ADR-0008/0015). The
            // application also blocks UPDATE/DELETE in code (MovementEngine); this trigger is the
            // last line of defence. THROW (severity 16) aborts the batch and rolls back the
            // offending UPDATE/DELETE, so inventory_transactions stays append-only.
            migrationBuilder.Sql(@"
                CREATE TRIGGER trg_inventory_transactions_immutable
                ON inventory_transactions
                AFTER UPDATE, DELETE
                AS
                BEGIN
                    SET NOCOUNT ON;
                    THROW 50000, 'inventory_transactions is append-only; correct stock with reversing movements', 1;
                END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_inventory_transactions_immutable;");
        }
    }
}
