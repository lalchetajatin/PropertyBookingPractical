using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyBooking.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddReasonAndActorToBookingHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Actor",
                table: "BookingHistories",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                table: "BookingHistories",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Actor",
                table: "BookingHistories");

            migrationBuilder.DropColumn(
                name: "Reason",
                table: "BookingHistories");
        }
    }
}
