using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LoanSource.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                table: "InvestorProfiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastName",
                table: "InvestorProfiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                table: "BorrowerProfiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastName",
                table: "BorrowerProfiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FirstName",
                table: "InvestorProfiles");

            migrationBuilder.DropColumn(
                name: "LastName",
                table: "InvestorProfiles");

            migrationBuilder.DropColumn(
                name: "FirstName",
                table: "BorrowerProfiles");

            migrationBuilder.DropColumn(
                name: "LastName",
                table: "BorrowerProfiles");
        }
    }
}
