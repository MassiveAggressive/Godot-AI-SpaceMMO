using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SpaceMMO.Data.Migrations
{
    /// <summary>
    /// The credit log becomes the pilot's transaction log: renamed (rows kept, they are all credit changes) and given
    /// Eter and Energy columns, so purchases paid with them are logged too.
    /// </summary>
    public partial class PilotTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(name: "credit_transactions", newName: "pilot_transactions");
            migrationBuilder.Sql("ALTER TABLE pilot_transactions RENAME CONSTRAINT pk_credit_transactions TO pk_pilot_transactions;");
            migrationBuilder.Sql("ALTER TABLE pilot_transactions RENAME CONSTRAINT fk_credit_transactions_pilots_pilot_id TO fk_pilot_transactions_pilots_pilot_id;");
            migrationBuilder.RenameIndex(
                name: "ix_credit_transactions_pilot_id_created_at",
                table: "pilot_transactions",
                newName: "ix_pilot_transactions_pilot_id_created_at");
            migrationBuilder.AddColumn<long>(
                name: "eter",
                table: "pilot_transactions",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
            migrationBuilder.AddColumn<long>(
                name: "energy",
                table: "pilot_transactions",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "energy", table: "pilot_transactions");
            migrationBuilder.DropColumn(name: "eter", table: "pilot_transactions");
            migrationBuilder.RenameIndex(
                name: "ix_pilot_transactions_pilot_id_created_at",
                table: "pilot_transactions",
                newName: "ix_credit_transactions_pilot_id_created_at");
            migrationBuilder.Sql("ALTER TABLE pilot_transactions RENAME CONSTRAINT fk_pilot_transactions_pilots_pilot_id TO fk_credit_transactions_pilots_pilot_id;");
            migrationBuilder.Sql("ALTER TABLE pilot_transactions RENAME CONSTRAINT pk_pilot_transactions TO pk_credit_transactions;");
            migrationBuilder.RenameTable(name: "pilot_transactions", newName: "credit_transactions");
        }
    }
}
