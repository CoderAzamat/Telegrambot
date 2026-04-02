using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DaysoBot.Migrations
{
    /// <inheritdoc />
    public partial class AddTempPlanIdToUser_v2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TempPlanId",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TempPlanId",
                table: "Users");
        }
    }
}
