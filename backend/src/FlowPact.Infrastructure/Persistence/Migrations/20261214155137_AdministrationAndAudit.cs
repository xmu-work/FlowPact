using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlowPact.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdministrationAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "char(36)", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "char(36)", nullable: true),
                    action = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    object_type = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    object_id = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true),
                    detail = table.Column<string>(type: "longtext", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_audit_logs_users_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_actor_user_id_created_at",
                table: "audit_logs",
                columns: new[] { "actor_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_created_at",
                table: "audit_logs",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_object_type_object_id_created_at",
                table: "audit_logs",
                columns: new[] { "object_type", "object_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_logs");
        }
    }
}
