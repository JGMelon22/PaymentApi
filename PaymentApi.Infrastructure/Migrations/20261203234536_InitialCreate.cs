using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PaymentApi.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261203234536_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Payments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OutTradeNo = table.Column<string>(type: "text", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Method = table.Column<int>(type: "integer", nullable: false),
                GatewayTransactionId = table.Column<string>(type: "text", nullable: true),
                QrCode = table.Column<string>(type: "text", nullable: true),
                QrCodeImageUrl = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Payments", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Payments_GatewayTransactionId",
            table: "Payments",
            column: "GatewayTransactionId");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_OutTradeNo",
            table: "Payments",
            column: "OutTradeNo",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Payments");
    }
}
