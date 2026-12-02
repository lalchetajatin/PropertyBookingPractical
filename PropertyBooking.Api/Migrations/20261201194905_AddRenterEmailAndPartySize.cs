using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyBooking.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddRenterEmailAndPartySize : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CustomerEmail",
                table: "Bookings");

            migrationBuilder.RenameColumn(
                name: "CustomerName",
                table: "Bookings",
                newName: "RenterEmail");

            migrationBuilder.AddColumn<int>(
                name: "PartySize",
                table: "Bookings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PartySize",
                table: "Bookings");

            migrationBuilder.RenameColumn(
                name: "RenterEmail",
                table: "Bookings",
                newName: "CustomerName");

            migrationBuilder.AddColumn<string>(
                name: "CustomerEmail",
                table: "Bookings",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }
    }
}
