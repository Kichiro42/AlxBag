# AlxBag Feature Plan Based on EUIStandaloneBags

This document records features found in EUIStandaloneBags v9.8.8 that may be useful for AlxBag. It is a planning document only; no feature in this list is implied to be approved for implementation.

Current decision: AlxBag will not implement a separate Junk system. Users should create and maintain Junk categories through the existing custom-category and rule system.

## Recommended implementation order

1. Extended list columns
2. Category groups
3. Drag-and-drop category management
4. Pinned and recent items
5. Bank view
6. Extended search syntax
7. Item quality presentation
8. Profiles
9. Gold and currency tracking
10. Performance improvements
11. Extended tooltips and item actions

## High-priority features

### 1. Bank view

- Display inventory and bank contents in one addon.
- Navigate between bags, bank tabs, and bank slots.
- Show empty bank slots.
- Support moving items between inventory and bank.
- Apply the same category system to bank contents.
- Optionally show bank contents while away from the bank.

### 2. Advanced item assignment

- Assign an item manually to a category.
- Remove a manual assignment.
- Store assignments by item ID.
- Assign items through the item context menu.
- Restore an item's previous category when an assignment is removed.
- Preserve the priority order: manual assignment, first matching custom rule, favorites, automatic category.

### 3. Category groups

- Put multiple categories into a shared group.
- Rename groups.
- Add and remove categories from groups.
- Collapse and expand groups.
- Generate group names automatically when appropriate.
- Allow custom group names.

### 4. Pinned and recent items

Add virtual categories for:

- Pinned Items.
- Recent Items.
- Junk Items.

Possible behavior:

- Pin an item permanently.
- Show recently acquired items.
- Hide or show each virtual category independently.
- Allow virtual categories to participate in the normal layout.

### 5. Junk and sell system

- Mark items as junk.
- Provide a dedicated Junk category.
- Show a junk marker on items.
- Detect grey-quality items automatically.
- Desaturate junk items visually.
- Prepare marked items for selling at a vendor.
- Show which items will be sold.

### 6. Extended list view

Support configurable list columns such as:

- Item name.
- Item level.
- Quality.
- Category.
- Upgrade track.
- Quantity.

Column behavior:

- Show and hide columns.
- Reorder columns by drag and drop.
- Resize columns.
- Sort by a column.
- Select ascending or descending order.
- Reset the column layout.

## Medium-priority features

### 7. Extended search

Support searching by:

- Item name.
- Item ID.
- Item level.
- Quality.
- Item type and subtype.
- Equipment slot.
- Vendor price.
- Binding status.
- Rarity.
- Upgrade track.
- Quest status.
- Crafting material status.
- Category.

Possible syntax examples:

```text
ilvl>=600
quality=epic
type=material
category="Crafting Materials"
```

### 8. Item quality presentation

- Color item borders by quality.
- Color item names by quality.
- Support custom quality colors.
- Highlight rare or otherwise important items.

### 9. Item and vendor actions

- Split item stacks.
- Move items between containers.
- Deposit items into the bank.
- Withdraw items from the bank.
- Sort items.
- Sell junk.
- Provide context-sensitive item actions.

### 10. Layout options

- Configure the number of columns.
- Configure item size.
- Configure item spacing.
- Configure category spacing.
- Configure horizontal or vertical category growth.
- Show or hide category headers.
- Automatically resize the window.
- Configure separate layouts for inventory and bank.

The existing Grid, Grid mini, List, and List mini modes must remain independent from category ordering and from the Largest Category as Anchor behavior.

### 11. Profiles

- Store settings per character.
- Support global profiles.
- Import and export profiles.
- Copy one profile to another.
- Switch profiles.
- Store view and layout settings independently where useful.

### 12. Gold and currency tracking

- Display current gold.
- Track gold per character.
- Record gold changes.
- Show a gold history.
- Optionally show silver and copper.
- Display selected currencies in a dedicated area.

### 13. Offline bank view

- Display the last known bank contents away from the bank.
- Store bank data per character.
- Show the offline bank as a virtual sidebar category.
- Refresh stored data when the bank is opened again.

## Lower-priority features

### 14. Search index and performance system

- Cache item data.
- Reuse item and UI elements.
- Pool frames and rows.
- Update only visible items when possible.
- Defer expensive refresh operations.
- Use bounded refresh budgets for large inventories.
- Separate item refreshes from layout refreshes.

### 15. Drag-and-drop category management

- Move categories directly by dragging them.
- Drag categories into groups.
- Remove categories from groups by dragging them out.
- Drop one category onto another to create a group.
- Drag items directly onto categories.
- Keep disabled categories and special categories protected from invalid moves.

This should replace the removed Up/Down controls rather than reintroducing them.

### 16. Category icons

- Choose an icon for a custom category.
- Use an item icon as a category icon.
- Display category icons in the sidebar and section headers.
- Reset a category icon.

### 17. Virtual category visibility

Allow each virtual category to be shown or hidden independently:

- Pinned Items.
- Recent Items.
- Junk.
- Offline Bank.

### 18. Extended tooltips

Optionally show:

- Item level.
- Quality.
- Category.
- Quantity.
- Binding status.
- Upgrade track.
- Equipment-set information.
- Item source or storage location.

### 19. Item visual customization

- Color item names.
- Display item level.
- Configure stack-count placement.
- Dim locked items.
- Desaturate junk items.
- Mark new items.
- Highlight pinned items.
- Use special borders for important items.

### 20. Settings organization

Consider separate settings pages for:

- Appearance.
- Categories and Rules.
- Search Help.
- Layout.
- Item Visuals.
- Gold Tracking.
- Profiles.
- Visibility.
- Quick Actions.

This will keep the settings window manageable as AlxBag grows.

## Design constraints for future work

- AlxBag remains fully English.
- Do not change existing view semantics without explicit approval.
- Grid and Grid mini continue using Largest Category as Anchor where currently configured.
- List and List mini category-sidebar sorting must remain independent from item sorting.
- ASC/DESC controls item ordering only; they must not silently change category-sidebar ordering.
- Avoid introducing additional nested scroll regions where one shared scroll region is sufficient.
- Every proposed feature should be reviewed before implementation.

