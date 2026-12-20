using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MusicServiceApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class TracksChanged : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AudioFileKey",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "FileSizeBytes",
                table: "Tracks");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "Tracks",
                newName: "UpdatedAt");

            migrationBuilder.AlterColumn<string>(
                name: "MimeType",
                table: "Tracks",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<int>(
                name: "DurationMs",
                table: "Tracks",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<bool>(
                name: "IsUploaded",
                table: "Tracks",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsUploaded",
                table: "Tracks");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                table: "Tracks",
                newName: "CreatedAt");

            migrationBuilder.AlterColumn<string>(
                name: "MimeType",
                table: "Tracks",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "DurationMs",
                table: "Tracks",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AudioFileKey",
                table: "Tracks",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "FileSizeBytes",
                table: "Tracks",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }
    }
}
