using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DelightsBoutique.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderItemImageUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "image_url",
                table: "order_items",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "image_url",
                table: "order_items");
        }
    }
}
