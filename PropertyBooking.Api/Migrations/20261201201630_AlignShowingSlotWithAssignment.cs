using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyBooking.Api.Migrations
{
    /// <inheritdoc />
    public partial class AlignShowingSlotWithAssignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PropertyAddress",
                table: "ShowingSlots");

            migrationBuilder.RenameColumn(
                name: "StartTime",
                table: "ShowingSlots",
                newName: "StartsAt");

            migrationBuilder.AddColumn<int>(
                name: "PropertyId",
                table: "ShowingSlots",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PropertyId",
                table: "ShowingSlots");

            migrationBuilder.RenameColumn(
                name: "StartsAt",
                table: "ShowingSlots",
                newName: "StartTime");

            migrationBuilder.AddColumn<string>(
                name: "PropertyAddress",
                table: "ShowingSlots",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }
    }
}
