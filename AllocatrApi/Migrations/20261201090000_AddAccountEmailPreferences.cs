using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AllocatrApi.Migrations;

public partial class AddAccountEmailPreferences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "EmailProjectInvitations", table: "AspNetUsers", type: "boolean", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<bool>(name: "EmailInvitationResponses", table: "AspNetUsers", type: "boolean", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<bool>(name: "EmailProjectChanges", table: "AspNetUsers", type: "boolean", nullable: false, defaultValue: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "EmailProjectInvitations", table: "AspNetUsers");
        migrationBuilder.DropColumn(name: "EmailInvitationResponses", table: "AspNetUsers");
        migrationBuilder.DropColumn(name: "EmailProjectChanges", table: "AspNetUsers");
    }
}
