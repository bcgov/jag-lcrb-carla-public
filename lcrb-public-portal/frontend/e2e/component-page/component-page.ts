// Shows each shared component in each state, for the browser tests. It is only in the component-page build.
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ALERT } from '@shared/ui/primitives/alert';
import { ALERT_DIALOG } from '@shared/ui/primitives/alert-dialog';
import { Badge } from '@shared/ui/primitives/badge';
import { Button } from '@shared/ui/primitives/button';
import { CARD } from '@shared/ui/primitives/card';
import { Checkbox } from '@shared/ui/primitives/checkbox';
import { DIALOG } from '@shared/ui/primitives/dialog';
import { Input } from '@shared/ui/primitives/input';
import { Label } from '@shared/ui/primitives/label';
import { LucideIcon } from '@shared/ui/primitives/lucide-icon';
import { RADIO_GROUP } from '@shared/ui/primitives/radio-group';
import { SELECT } from '@shared/ui/primitives/select';
import { Switch } from '@shared/ui/primitives/switch';
import { TABLE } from '@shared/ui/primitives/table';
import { TABS } from '@shared/ui/primitives/tabs';
import { Textarea } from '@shared/ui/primitives/textarea';
import { Tooltip } from '@shared/ui/primitives/tooltip';

@Component({
  selector: 'app-root',
  imports: [
    ...ALERT,
    ...ALERT_DIALOG,
    Badge,
    Button,
    ...CARD,
    Checkbox,
    ...DIALOG,
    Input,
    Label,
    LucideIcon,
    ...RADIO_GROUP,
    ...SELECT,
    Switch,
    ...TABLE,
    ...TABS,
    Textarea,
    Tooltip,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="mx-auto max-w-4xl space-y-8 p-4">
      <h1 class="text-2xl font-bold">Shared components</h1>

      <section id="button" class="space-y-3">
        <h2 class="text-lg font-semibold">Button</h2>
        <div class="flex flex-wrap items-center gap-3">
          <button uiButton id="button-default">Submit</button>
          <button uiButton id="button-outline" variant="outline">Save draft</button>
          <button uiButton variant="secondary">Secondary</button>
          <button uiButton id="button-ghost" variant="ghost">Ghost</button>
          <button uiButton variant="destructive">Delete</button>
          <button uiButton variant="link">Link</button>
        </div>
        <div class="flex flex-wrap items-center gap-3">
          <button uiButton size="sm">Small</button>
          <button uiButton size="lg">Large</button>
          <button uiButton size="icon" aria-label="Close"><svg lucide="X"></svg></button>
          <button uiButton disabled>Disabled</button>
          <button uiButton variant="outline" disabled>Disabled</button>
        </div>
      </section>

      <section id="input" class="space-y-3">
        <h2 class="text-lg font-semibold">Input</h2>
        <div class="grid gap-4 sm:grid-cols-2">
          <div class="space-y-1.5">
            <label uiLabel for="input-default">Licence number</label>
            <input uiInput id="input-default" placeholder="For example 123456" />
          </div>
          <div class="space-y-1.5">
            <label uiLabel for="input-filled">Establishment</label>
            <input uiInput id="input-filled" value="Harbour Restaurant" />
          </div>
          <div class="space-y-1.5">
            <label uiLabel for="input-error">Email</label>
            <input
              uiInput
              id="input-error"
              value="name@"
              aria-invalid="true"
              aria-describedby="input-error-text"
            />
            <p id="input-error-text" class="text-destructive text-sm">
              Enter a full email address.
            </p>
          </div>
          <div class="space-y-1.5">
            <label uiLabel for="input-disabled">Account</label>
            <input uiInput id="input-disabled" value="Not editable" disabled />
          </div>
        </div>
      </section>

      <section id="textarea" class="space-y-3">
        <h2 class="text-lg font-semibold">Text area</h2>
        <label uiLabel for="textarea-default">Description</label>
        <textarea uiTextarea id="textarea-default" placeholder="Describe the change"></textarea>
        <label uiLabel for="textarea-error">Reason</label>
        <textarea uiTextarea id="textarea-error" aria-invalid="true"></textarea>
      </section>

      <section id="select" class="space-y-3">
        <h2 class="text-lg font-semibold">Select</h2>
        <div class="grid gap-4 sm:grid-cols-2">
          <div class="space-y-1.5">
            <label uiLabel for="select-default">Licence type</label>
            <ui-select>
              <button uiSelectTrigger id="select-default" class="w-full">
                <span uiSelectValue placeholder="Select a type"></span>
              </button>
              <ng-template uiSelectContent>
                <ui-select-item value="fp">Food Primary</ui-select-item>
                <ui-select-item value="lp">Liquor Primary</ui-select-item>
                <ui-select-item value="crs">Cannabis Retail Store</ui-select-item>
              </ng-template>
            </ui-select>
          </div>
          <div class="space-y-1.5">
            <label uiLabel for="select-disabled">Region</label>
            <ui-select disabled defaultValue="van">
              <button uiSelectTrigger id="select-disabled" class="w-full">
                <span uiSelectValue placeholder="Select a region"></span>
              </button>
              <ng-template uiSelectContent>
                <ui-select-item value="van">Vancouver Island</ui-select-item>
              </ng-template>
            </ui-select>
          </div>
        </div>
      </section>

      <section id="checkbox" class="space-y-3">
        <h2 class="text-lg font-semibold">Checkbox</h2>
        <div class="flex items-center gap-2">
          <button uiCheckbox id="checkbox-default"></button>
          <label uiLabel for="checkbox-default">I agree to the terms</label>
        </div>
        <div class="flex items-center gap-2">
          <button uiCheckbox id="checkbox-checked" defaultChecked></button>
          <label uiLabel for="checkbox-checked">Send me a receipt</label>
        </div>
        <div class="flex items-center gap-2">
          <button uiCheckbox id="checkbox-disabled" disabled></button>
          <label uiLabel for="checkbox-disabled">Not available</label>
        </div>
      </section>

      <section id="radio-group" class="space-y-3">
        <h2 class="text-lg font-semibold" id="radio-title">Radio group</h2>
        <div uiRadioGroup defaultValue="yes" aria-labelledby="radio-title">
          <div class="flex items-center gap-2">
            <button uiRadioGroupItem id="radio-yes" value="yes"></button>
            <label uiLabel for="radio-yes">Yes</label>
          </div>
          <div class="flex items-center gap-2">
            <button uiRadioGroupItem id="radio-no" value="no"></button>
            <label uiLabel for="radio-no">No</label>
          </div>
          <div class="flex items-center gap-2">
            <button uiRadioGroupItem id="radio-disabled" value="unknown" disabled></button>
            <label uiLabel for="radio-disabled">Not available</label>
          </div>
        </div>
      </section>

      <section id="switch" class="space-y-3">
        <h2 class="text-lg font-semibold">Switch</h2>
        <div class="flex items-center gap-2">
          <button uiSwitch id="switch-default"></button>
          <label uiLabel for="switch-default">Email notices</label>
        </div>
        <div class="flex items-center gap-2">
          <button uiSwitch id="switch-checked" defaultChecked></button>
          <label uiLabel for="switch-checked">Renewal reminders</label>
        </div>
        <div class="flex items-center gap-2">
          <button uiSwitch id="switch-disabled" disabled></button>
          <label uiLabel for="switch-disabled">Not available</label>
        </div>
      </section>

      <section id="tabs" class="space-y-3">
        <h2 class="text-lg font-semibold">Tabs</h2>
        <div uiTabs value="details">
          <div uiTabsList aria-label="Licence">
            <button uiTabsTrigger value="details">Details</button>
            <button uiTabsTrigger value="documents">Documents</button>
            <button uiTabsTrigger value="history">History</button>
          </div>
          <div uiTabsContent value="details">Details of the licence.</div>
          <div uiTabsContent value="documents">Documents of the licence.</div>
          <div uiTabsContent value="history">History of the licence.</div>
        </div>
      </section>

      <section id="table" class="space-y-3">
        <h2 class="text-lg font-semibold">Table</h2>
        <ui-table>
          <thead uiTableHeader>
            <tr uiTableRow>
              <th uiTableHead scope="col">Licence</th>
              <th uiTableHead scope="col">Type</th>
              <th uiTableHead scope="col">Expiry date</th>
              <th uiTableHead scope="col">Status</th>
            </tr>
          </thead>
          <tbody uiTableBody>
            <tr uiTableRow>
              <td uiTableCell>123456</td>
              <td uiTableCell>Food Primary</td>
              <td uiTableCell>2027-03-31</td>
              <td uiTableCell><span uiBadge>Active</span></td>
            </tr>
            <tr uiTableRow>
              <td uiTableCell>654321</td>
              <td uiTableCell>Liquor Primary</td>
              <td uiTableCell>2027-01-15</td>
              <td uiTableCell><span uiBadge variant="outline">Renewal due</span></td>
            </tr>
          </tbody>
        </ui-table>
      </section>

      <section id="alert" class="space-y-3">
        <h2 class="text-lg font-semibold">Alert</h2>
        <div uiAlert>
          <svg lucide="Info"></svg>
          <div uiAlertTitle>Your licence renews soon</div>
          <div uiAlertDescription>Pay the fee before the expiry date.</div>
        </div>
        <div uiAlert variant="success">
          <svg lucide="CheckCircle2"></svg>
          <div uiAlertTitle>Application submitted</div>
          <div uiAlertDescription>We sent a receipt to your email address.</div>
        </div>
        <div uiAlert variant="warning">
          <svg lucide="AlertTriangle"></svg>
          <div uiAlertTitle>Documents are missing</div>
          <div uiAlertDescription>Add the floor plan to continue.</div>
        </div>
        <div uiAlert variant="destructive">
          <svg lucide="AlertCircle"></svg>
          <div uiAlertTitle>Payment failed</div>
          <div uiAlertDescription>Try again, or use a different card.</div>
        </div>
      </section>

      <section id="card" class="space-y-3">
        <h2 class="text-lg font-semibold">Card</h2>
        <div uiCard>
          <div uiCardHeader>
            <div uiCardTitle>Harbour Restaurant</div>
            <div uiCardDescription>Food Primary licence 123456</div>
          </div>
          <div uiCardContent>The licence is active until 2027-03-31.</div>
          <div uiCardFooter><button uiButton variant="outline">View licence</button></div>
        </div>
      </section>

      <section id="badge" class="space-y-3">
        <h2 class="text-lg font-semibold">Badge</h2>
        <div class="flex flex-wrap gap-3">
          <span uiBadge>Active</span>
          <span uiBadge variant="secondary">Draft</span>
          <span uiBadge variant="outline">In review</span>
          <span uiBadge variant="destructive">Expired</span>
        </div>
      </section>

      <section id="overlays" class="space-y-3">
        <h2 class="text-lg font-semibold">Dialog, alert dialog and tooltip</h2>
        <div class="flex flex-wrap gap-3">
          <ui-dialog>
            <button uiButton uiDialogTrigger id="dialog-open" variant="outline">Open dialog</button>
            <ui-dialog-content *uiDialogPortal>
              <div uiDialogHeader>
                <h2 uiDialogTitle>Add a contact</h2>
                <p uiDialogDescription>The contact receives the licence notices.</p>
              </div>
              <div class="space-y-1.5">
                <label uiLabel for="dialog-name">Full name</label>
                <input uiInput id="dialog-name" />
              </div>
              <div uiDialogFooter><button uiButton>Add contact</button></div>
            </ui-dialog-content>
          </ui-dialog>
          <ui-alert-dialog>
            <button uiButton uiAlertDialogTrigger id="alert-dialog-open" variant="outline">
              Open alert dialog
            </button>
            <ui-alert-dialog-content *uiAlertDialogPortal>
              <div uiAlertDialogHeader>
                <h2 uiAlertDialogTitle>Cancel the application?</h2>
                <p uiAlertDialogDescription>You cannot get the application back.</p>
              </div>
              <div uiAlertDialogFooter>
                <button uiAlertDialogCancel>Keep</button>
                <button uiAlertDialogAction>Cancel application</button>
              </div>
            </ui-alert-dialog-content>
          </ui-alert-dialog>
          <button uiButton id="tooltip-open" variant="outline" [uiTooltip]="tip">Fees</button>
          <ng-template #tip>The fee depends on the licence type.</ng-template>
        </div>
      </section>
    </main>
  `,
})
export class ComponentPage {}
