using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlowPact.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FolderNameUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER TABLE `folders` DROP INDEX `IX_folders_owner_id_name`, "
                + "ADD UNIQUE INDEX `IX_folders_owner_id_name` (`owner_id`, `name`);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER TABLE `folders` DROP INDEX `IX_folders_owner_id_name`, "
                + "ADD INDEX `IX_folders_owner_id_name` (`owner_id`, `name`);");
        }
    }
}
